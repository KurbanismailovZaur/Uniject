using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Uniject.Attributes;
using Uniject.Reflection;
using Unity.PerformanceTesting;

namespace Uniject.Tests.Performance.CPU
{
    public sealed class InjectionPlanCpuTests
    {
        private interface IService { }

        private sealed class Service : IService
        {
            [Inject]
            public Service() { }
        }

        private sealed class Node
        {
            public readonly IService service;

            [Inject]
            public Node(IService service) => this.service = service;
        }

        private sealed class Target
        {
            public Node First { get; private set; }
            public Node Second { get; private set; }

            [Inject]
            private void Construct(Node first, Node second)
            {
                First = first;
                Second = second;
            }
        }

        [Test, Performance]
        public void Inject_TransientSiblingsWithSharedService()
        {
            using var container = CreateContainer();
            var target = new Target();
            container.Inject(target);
            Measure.Method(() => container.Inject(target))
                .SampleGroup(new SampleGroup("Inject", SampleUnit.Nanosecond))
                .Run();

            Assert.That(target.First, Is.Not.SameAs(target.Second));
            Assert.That(target.First.service, Is.SameAs(target.Second.service));
        }

        [Test, Performance]
        public void Build_FreshContainerWithQueueAndDispose()
        {
            var target = new Target();
            Measure.Method(() =>
                {
                    using var container = CreateContainer();
                    container.AddToInjectionQueue(target);
                    container.Build();
                })
                .SampleGroup(new SampleGroup("FullCycle", SampleUnit.Nanosecond))
                .Run();

            Assert.That(target.First, Is.Not.SameAs(target.Second));
            Assert.That(target.First.service, Is.SameAs(target.Second.service));
        }

        [Test, Performance]
        public void Inject_FirstUseWithWarmRuntimeReflection()
        {
            // Сбрасываем только планы собственных типов. Домен и метаданные CLR уже прогреты.
            using var container = CreateContainer();
            container.Resolve<Service>();
            var target = new Target();
            var caches = new[]
            {
                Cache("_constructors", typeof(Node)),
                Cache("_methods", typeof(Target)),
                Cache("_constructorInvokers", typeof(Node)),
                Cache("_methodInvokers", typeof(Target))
            };

            try
            {
                container.Inject(target);
                Measure.Method(() => container.Inject(target))
                    .SetUp(() =>
                    {
                        foreach (var item in caches)
                            item.cache?.Remove(item.type);
                    })
                    .SampleGroup(new SampleGroup("FirstUse", SampleUnit.Nanosecond))
                    .Run();
            }
            finally
            {
                foreach (var item in caches)
                {
                    if (item.existed)
                        item.cache[item.type] = item.previous;
                    else
                        item.cache?.Remove(item.type);
                }
            }

            Assert.That(target.First, Is.Not.SameAs(target.Second));
            Assert.That(target.First.service, Is.SameAs(target.Second.service));
        }

        private static (IDictionary cache, System.Type type, bool existed, object previous) Cache(
            string name, System.Type type)
        {
            // До появления генерации существовали только словари метаданных.
            var field = typeof(ReflectionCache).GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
            var cache = (IDictionary)field?.GetValue(null);
            if (name is "_constructors" or "_methods")
                Assert.That(cache, Is.Not.Null);

            return (cache, type, cache?.Contains(type) == true, cache?[type]);
        }

        private static Container CreateContainer()
        {
            var container = new Container();
            container.Bind<Service>().AsCached();
            container.Bind<IService>().To<Service>().FromResolve();
            container.Bind<Node>();
            return container;
        }
    }
}
