using NUnit.Framework;
using Uniject.Attributes;
using UnityEngine.Scripting;

namespace Uniject.Tests
{
    public sealed class InjectionPlayerTests
    {
        private sealed class Service
        {
            public readonly int value;

            [Inject]
            public Service(int value) => this.value = value;

            // Оба конструктора должны остаться в Player, иначе тест не проверит выбор.
            [Preserve]
            public Service(int first, int second) => value = -1;
        }

        private abstract class Base<T>
        {
            public T Instance { get; private set; }

            [Inject]
            private void Construct(T service) => Instance = service;
        }

        private sealed class Target : Base<Service> { }

        [Test]
        public void Stripping_KeepsMarkedConstructorAndInheritedPrivateInjection()
        {
            using var container = new Container();
            InjectContext captured = default;
            container.Bind<int>().FromMethod(context =>
            {
                captured = context;
                return 42;
            });
            container.Bind<Service>().AsCached();
            var target = new Target();
            container.Inject(target);

            Assert.That(target.Instance, Is.SameAs(container.Resolve<Service>()));
            Assert.That(target.Instance.value, Is.EqualTo(42));
            Assert.That(captured.ConsumerType, Is.EqualTo(typeof(Service)));
            Assert.That(captured.ParameterInfo.ParameterType, Is.EqualTo(typeof(int)));
            Assert.That(captured.ParameterInfo.Member.DeclaringType, Is.EqualTo(typeof(Service)));
        }
    }
}
