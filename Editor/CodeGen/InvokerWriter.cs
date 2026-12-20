using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Uniject.CodeGen
{
    internal sealed class InvokerWriter
    {
        private readonly ModuleDefinition _module;
        private readonly TypeReference _arguments;
        private readonly TypeReference _exception;
        private readonly MethodReference _getType;
        private readonly MethodReference _get;
        private readonly MethodReference _getTarget;
        private readonly MethodReference _wrap;
        private readonly MethodReference _preserve;

        internal InvokerWriter(ModuleDefinition module, AssemblyNameReference runtime, AssemblyNameReference unity)
        {
            _module = module;
            var types = module.TypeSystem;
            _arguments = new TypeReference("Uniject.Reflection", "InjectionArguments", module, runtime, true);
            var type = new TypeReference("System", "Type", module, types.CoreLibrary);
            var handle = new TypeReference("System", "RuntimeTypeHandle", module, types.CoreLibrary, true);
            _getType = new MethodReference("GetTypeFromHandle", type, type);
            _getType.Parameters.Add(new ParameterDefinition(handle));
            _get = new MethodReference("Get", types.Object, _arguments) { HasThis = true };
            _get.Parameters.Add(new ParameterDefinition(type));
            _get.Parameters.Add(new ParameterDefinition(types.Int32));
            _getTarget = new MethodReference("get_Target", types.Object, _arguments) { HasThis = true };
            _exception = new TypeReference("System", "Exception", module, types.CoreLibrary);
            var wrapper = new TypeReference("System.Reflection", "TargetInvocationException", module, types.CoreLibrary);
            _wrap = new MethodReference(".ctor", types.Void, wrapper) { HasThis = true };
            _wrap.Parameters.Add(new ParameterDefinition(_exception));
            var preserve = new TypeReference("UnityEngine.Scripting", "PreserveAttribute", module, unity);
            _preserve = new MethodReference(".ctor", types.Void, preserve) { HasThis = true };
        }

        internal bool Add(MethodDefinition target, string name)
        {
            var type = target.DeclaringType;
            if (target.HasGenericParameters || target.CallingConvention == MethodCallingConvention.VarArg ||
                type.Methods.Any(m => m.Name == name) ||
                target.Parameters.Any(p => !CanPass(p.ParameterType)))
                return false;

            var invoker = new MethodDefinition(name, MethodAttributes.Private | MethodAttributes.Static |
                MethodAttributes.HideBySig, _module.TypeSystem.Object);
            invoker.Parameters.Add(new ParameterDefinition(_arguments));
            invoker.CustomAttributes.Add(new CustomAttribute(_preserve));
            type.Methods.Add(invoker);

            var body = invoker.Body;
            body.InitLocals = true;
            var il = body.GetILProcessor();
            var call = BindDeclaringType(target);

            // Разрешение каждого параметра выполняется перед try. Ошибка зависимости
            // должна дойти до TryResolve без обёртки TargetInvocationException.
            foreach (var parameter in target.Parameters)
            {
                var local = new VariableDefinition(parameter.ParameterType);
                body.Variables.Add(local);
                il.Emit(OpCodes.Ldarga, invoker.Parameters[0]);
                il.Emit(OpCodes.Ldtoken, parameter.ParameterType);
                il.Emit(OpCodes.Call, _getType);
                il.Emit(OpCodes.Ldc_I4, parameter.Index);
                il.Emit(OpCodes.Call, _get);
                il.Emit(OpCodes.Unbox_Any, parameter.ParameterType);
                il.Emit(OpCodes.Stloc, local);
            }

            var start = il.Create(OpCodes.Nop);
            il.Append(start);
            if (!target.IsConstructor)
            {
                il.Emit(OpCodes.Ldarga, invoker.Parameters[0]);
                il.Emit(OpCodes.Call, _getTarget);
                il.Emit(OpCodes.Castclass, call.DeclaringType);
            }

            foreach (var argument in body.Variables)
                il.Emit(OpCodes.Ldloc, argument);

            var result = new VariableDefinition(_module.TypeSystem.Object);
            body.Variables.Add(result);
            if (target.IsConstructor)
                il.Emit(OpCodes.Newobj, call);
            else
            {
                il.Emit(target.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, call);
                if (target.ReturnType.MetadataType != MetadataType.Void)
                    il.Emit(OpCodes.Pop);
                il.Emit(OpCodes.Ldnull);
            }

            il.Emit(OpCodes.Stloc, result);
            var done = il.Create(OpCodes.Ldloc, result);
            il.Emit(OpCodes.Leave, done);
            var handler = il.Create(OpCodes.Newobj, _wrap);
            il.Append(handler);
            il.Emit(OpCodes.Throw);
            il.Append(done);
            il.Emit(OpCodes.Ret);

            body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch)
            {
                CatchType = _exception,
                TryStart = start,
                TryEnd = handler,
                HandlerStart = handler,
                HandlerEnd = done
            });
            return true;
        }

        private static bool CanPass(TypeReference type)
        {
            if (type.IsByReference || type.IsPointer || type.IsFunctionPointer ||
                type.IsRequiredModifier || type.IsOptionalModifier || type.MetadataType == MetadataType.TypedByReference)
                return false;

            if (!type.IsValueType || type.IsPrimitive)
                return true;

            try
            {
                var definition = type.Resolve();
                return definition != null && !definition.CustomAttributes.Any(a =>
                    a.AttributeType.FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute");
            }
            catch (AssemblyResolutionException)
            {
                // Если сигнатуру нельзя проверить, оставляем рефлексию только для неё.
                return false;
            }
        }

        private static MethodReference BindDeclaringType(MethodDefinition target)
        {
            var type = target.DeclaringType;
            if (!type.HasGenericParameters)
                return target;

            var owner = new GenericInstanceType(type);
            foreach (var parameter in type.GenericParameters)
                owner.GenericArguments.Add(parameter);

            var method = new MethodReference(target.Name, target.ReturnType, owner) { HasThis = true };
            foreach (var parameter in target.Parameters)
                method.Parameters.Add(new ParameterDefinition(parameter.ParameterType));

            return method;
        }
    }
}
