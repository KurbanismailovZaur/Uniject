using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Unity.CompilationPipeline.Common.Diagnostics;
using Unity.CompilationPipeline.Common.ILPostProcessing;

namespace Uniject.CodeGen
{
    internal sealed class InjectionPostProcessor : ILPostProcessor
    {
        private const string RuntimeName = "Uniject";
        private const string CoreName = "UnityEngine.CoreModule";
        private const string Inject = "Uniject.Attributes.InjectAttribute";
        private const string Preserve = "UnityEngine.Scripting.PreserveAttribute";

        public override ILPostProcessor GetInstance() => this;

        public override bool WillProcess(ICompiledAssembly assembly) =>
            !assembly.Defines.Contains("UNIJECT_DISABLE_BAKING") &&
            assembly.References.Any(path => IsReference(path, RuntimeName));

        private static bool IsReference(string path, string name)
        {
            var file = Path.GetFileNameWithoutExtension(path);
            return file == name || file == name + ".ref";
        }

        public override ILPostProcessResult Process(ICompiledAssembly assembly)
        {
            var diagnostics = new List<DiagnosticMessage>();
            try
            {
                return new ILPostProcessResult(Bake(assembly), diagnostics);
            }
            catch (Exception exception)
            {
                // Не отдаём частично переписанную сборку. Исходный IL поддерживает рефлексию.
                diagnostics.Add(new DiagnosticMessage
                {
                    DiagnosticType = DiagnosticType.Warning,
                    MessageData = $"Uniject: не удалось подготовить {assembly.Name}. " +
                        $"Остаётся вызов через рефлексию. {exception}"
                });
                return new ILPostProcessResult(null, diagnostics);
            }
        }

        private static InMemoryAssembly Bake(ICompiledAssembly assembly)
        {
            using var resolver = new DefaultAssemblyResolver();
            foreach (var directory in assembly.References.Select(Path.GetDirectoryName).Distinct())
                resolver.AddSearchDirectory(directory);

            var input = assembly.InMemoryAssembly;
            var symbols = input.PdbData?.Length > 0;
            using var pe = new MemoryStream(input.PeData);
            using var pdb = symbols ? new MemoryStream(input.PdbData) : null;
            using var module = ModuleDefinition.ReadModule(pe, new ReaderParameters
            {
                AssemblyResolver = resolver,
                ReadSymbols = symbols,
                SymbolStream = pdb,
                SymbolReaderProvider = symbols ? new PortablePdbReaderProvider() : null
            });

            var runtime = module.AssemblyReferences.FirstOrDefault(r => r.Name == RuntimeName);
            if (runtime == null)
                return null;

            var unity = module.AssemblyReferences.FirstOrDefault(r => r.Name == CoreName);
            if (unity == null)
            {
                // Roslyn исключает неиспользуемые ссылки. Для Preserve берём точную
                // версию CoreModule из входов компилятора, если asmdef её допускает.
                var path = assembly.References.FirstOrDefault(r => IsReference(r, CoreName));
                if (path == null)
                    return null;

                using var core = ModuleDefinition.ReadModule(path);
                unity = AssemblyNameReference.Parse(core.Assembly.Name.FullName);
                module.AssemblyReferences.Add(unity);
            }

            var writer = new InvokerWriter(module, runtime, unity);
            var requested = FindRequestedTypes(module);
            var changed = false;
            foreach (var type in module.GetTypes())
            {
                if (!type.IsClass || type.IsValueType || type.IsInterface || type.IsAbstract && type.IsSealed)
                    continue;

                var inject = type.Methods.Where(m => !m.IsStatic && !m.IsConstructor && HasInject(m)).ToArray();
                if (inject.Length == 1 && inject[0].HasParameters &&
                    !type.Methods.Any(m => !m.IsStatic && !m.IsConstructor && m != inject[0] && MayHaveDerivedInject(m)))
                    changed |= writer.Add(inject[0], "<Uniject>Inject");

                if (type.IsAbstract || !IsPlainClass(type))
                    continue;

                var constructors = type.Methods.Where(m => m.IsConstructor && !m.IsStatic && m.IsPublic).ToArray();
                var marked = constructors.Where(HasInject).ToArray();
                // При неоднозначном выборе решение остаётся за ReflectionCache.
                if (marked.Length == 1 && !constructors.Any(m => m != marked[0] && MayHaveDerivedInject(m)))
                    changed |= writer.Add(marked[0], "<Uniject>New");
                else if (constructors.Length == 1 && (requested.Contains(type.FullName) ||
                    constructors[0].CustomAttributes.Any(a => a.AttributeType.FullName == Preserve)))
                    changed |= writer.Add(constructors[0], "<Uniject>New");
            }

            if (!changed)
                return null;

            using var result = new MemoryStream();
            using var debug = new MemoryStream();
            module.Write(result, new WriterParameters
            {
                WriteSymbols = symbols,
                SymbolWriterProvider = symbols ? new PortablePdbWriterProvider() : null,
                SymbolStream = symbols ? debug : null
            });
            return new InMemoryAssembly(result.ToArray(), debug.ToArray());
        }

        private static bool HasInject(MethodDefinition method) =>
            method.CustomAttributes.Any(a => a.AttributeType.FullName == Inject &&
                a.AttributeType.Scope.Name == RuntimeName);

        private static bool MayHaveDerivedInject(MethodDefinition method)
        {
            // IsDefined в ReflectionCache учитывает и пользовательские наследники InjectAttribute.
            foreach (var attribute in method.CustomAttributes)
            {
                var type = attribute.AttributeType;
                try
                {
                    while (type != null && type.Scope.Name is not ("mscorlib" or "netstandard" or
                               "System.Runtime" or "UnityEngine.CoreModule"))
                    {
                        if (type.FullName == Inject && type.Scope.Name == RuntimeName)
                            return true;

                        var definition = type.Resolve();
                        if (definition == null)
                            return true;

                        type = definition.BaseType;
                    }
                }
                catch (AssemblyResolutionException)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsPlainClass(TypeDefinition type)
        {
            // Внешний базовый тип может быть компонентом Unity.
            while (type.BaseType != null)
            {
                var parent = type.BaseType.GetElementType();
                if (parent.FullName == "System.Object")
                    return true;

                if (parent.Scope != type.Module)
                    return false;

                type = parent.Resolve();
            }

            return false;
        }

        private static HashSet<string> FindRequestedTypes(ModuleDefinition module)
        {
            var result = new HashSet<string>();
            foreach (var type in module.GetTypes())
            foreach (var method in type.Methods)
            {
                if (!method.HasBody)
                    continue;

                foreach (var instruction in method.Body.Instructions)
                {
                    if (instruction.Operand is not GenericInstanceMethod call ||
                        call.DeclaringType.Scope.Name != RuntimeName)
                        continue;

                    var index = call.Name switch
                    {
                        "Bind" or "To" or "Instantiate" or "ByInstaller" or "BindPool" => 0,
                        "BindFactory" => call.GenericArguments.Count - 2,
                        _ => -1
                    };

                    if (index < 0)
                        continue;

                    var argument = call.GenericArguments[index];
                    if (argument is GenericInstanceType instance)
                        argument = instance.ElementType;
                    if (argument.Scope == module)
                        result.Add(argument.FullName);
                }
            }

            return result;
        }
    }
}
