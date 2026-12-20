using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Uniject.Attributes;
using Uniject.Bindings;
using Uniject.Exceptions;
using Uniject.InstanceGetters;
using Uniject.Reflection;
using UnityEngine.Scripting;

namespace Uniject.Tests
{
    public sealed class InjectionPlanTests
    {
        private sealed class CustomInjectAttribute : InjectAttribute { }

        private sealed class ByReference
        {
            [Inject]
            public ByReference(ref int value) { }

            [Inject]
            private void Construct(ref int value) { }
        }

        private sealed class Implicit { }

        private sealed class Ambiguous
        {
            [Inject]
            public Ambiguous() { }

            [CustomInject]
            public Ambiguous(int other) { }

            [Inject]
            private void First(int value) { }

            [CustomInject]
            private void Second(int value) { }
        }

        private class BaseTarget
        {
            public int Value { get; protected set; }

            [Inject]
            protected virtual void Construct(int value) => Value = value;
        }

        private sealed class DerivedTarget : BaseTarget
        {
            protected override void Construct(int value) => Value = value + 1;
        }

        private sealed class GenericTarget<T>
        {
            public readonly T first;
            public T Last { get; private set; }

            [Inject]
            public GenericTarget(T dependency) => first = dependency;

            [Inject]
            private int Initialize(T dependency)
            {
                Last = dependency;
                return 1;
            }
        }

        private sealed class Selected
        {
            public readonly int value;

            [Inject]
            public Selected(int value) => this.value = value;

            [Preserve]
            public Selected(int value, string ignored) => throw new InvalidOperationException();
        }

        private sealed class Fallback
        {
            public readonly int value;

            public Fallback() => value = -1;
            public Fallback(int value) => this.value = value;
        }

        private sealed class Failing
        {
            [Inject]
            public Failing(int value)
            {
                if (value == 0)
                    throw new InvalidOperationException("constructor");
            }

            [Inject]
            private void Construct(int value) => throw new InvalidOperationException("method");
        }

        private sealed class Siblings
        {
            public readonly int first;
            public readonly int second;

            [Inject]
            public Siblings(int first, int second)
            {
                this.first = first;
                this.second = second;
            }
        }

        private sealed class ReversedTargets : List<object>, IEnumerable<object>
        {
            IEnumerator<object> IEnumerable<object>.GetEnumerator()
            {
                for (var i = Count - 1; i >= 0; i--)
                    yield return this[i];
            }
        }

        private sealed class Queued
        {
            private readonly Action _action;
            public Queued(Action action) => _action = action;

            [Inject]
            private void Construct(Container container) => _action();
        }

        [Test]
        public void GeneratedInvokers_ArePresentOnlyForSupportedMembers()
        {
            using var container = new Container();
            container.Bind<Implicit>();
            Assert.That(container.Resolve<Implicit>(), Is.Not.Null);

            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
            Assert.That(typeof(ByReference).GetMethod("<Uniject>New", flags), Is.Null);
            Assert.That(typeof(ByReference).GetMethod("<Uniject>Inject", flags), Is.Null);
#if UNIJECT_DISABLE_BAKING
            Assert.That(typeof(Implicit).GetMethod("<Uniject>New", flags), Is.Null);
            Assert.That(typeof(Selected).GetMethod("<Uniject>New", flags), Is.Null);
            Assert.That(typeof(BaseTarget).GetMethod("<Uniject>Inject", flags), Is.Null);
#else
            Assert.That(typeof(Implicit).GetMethod("<Uniject>New", flags), Is.Not.Null);
            Assert.That(typeof(Selected).GetMethod("<Uniject>New", flags), Is.Not.Null);
            Assert.That(typeof(BaseTarget).GetMethod("<Uniject>Inject", flags), Is.Not.Null);
#endif
            Assert.That(typeof(Fallback).GetMethod("<Uniject>New", flags), Is.Null);
        }

        [Test]
        public void DerivedInjectAttribute_DoesNotHideAmbiguousChoice()
        {
            using var container = new Container();
            container.BindInstance(1);
            Assert.Throws<InvalidOperationException>(() => container.Instantiate<Ambiguous>());
            Assert.Throws<InvalidOperationException>(() => container.Inject(new Ambiguous()));
        }

        [Test]
        public void ConstructorSelection_BothPaths_KeepPriorityAndValues()
        {
            using var container = new Container();
            container.BindInstance(42);

            Assert.That(container.Instantiate<Selected>().value, Is.EqualTo(42));
            Assert.That(container.Instantiate<Fallback>().value, Is.EqualTo(42));
        }

        [Test]
        public void ClosedGeneric_ConstructorAndPrivateMethod_UseIndependentArguments()
        {
            using var container = new Container();
            var number = 0;
            container.Bind<int>().FromMethod(_ => ++number);
            container.BindInstance("reference");

            var first = container.Instantiate<GenericTarget<int>>();
            var second = container.Instantiate<GenericTarget<string>>();
            Assert.That(first.Last, Is.Zero);
            container.Inject(first);
            container.Inject(second);

            Assert.That(first.first, Is.EqualTo(1));
            Assert.That(first.Last, Is.EqualTo(2));
            Assert.That(second.first, Is.EqualTo("reference"));
            Assert.That(second.Last, Is.EqualTo("reference"));
        }

        [Test]
        public void InheritedVirtualMethod_UsesOverrideAndRuntimeConsumer()
        {
            using var container = new Container();
            var target = new DerivedTarget();
            InjectContext captured = default;
            container.Bind<int>().FromMethod(context =>
            {
                captured = context;
                return 5;
            });

            container.Inject(target);

            Assert.That(target.Value, Is.EqualTo(6));
            Assert.That(captured.ConsumerInstance, Is.SameAs(target));
            Assert.That(captured.ConsumerType, Is.EqualTo(typeof(DerivedTarget)));
            Assert.That(captured.ParameterInfo.Member.DeclaringType, Is.EqualTo(typeof(BaseTarget)));
        }

        [Test]
        public void NestedMissingDependencyAndThrowingTarget_AreDistinctAndCanRetry()
        {
            using var container = new Container();
            container.Bind<Failing>();
            Assert.That(container.TryResolve<Failing>().resolved, Is.False);
            Assert.Throws<NoBindingFoundException>(() => container.Instantiate<Failing>());
            var value = 0;
            container.Bind<int>().FromMethod(_ => value);

            var constructor = Assert.Throws<TargetInvocationException>(() => container.TryResolve<Failing>());
            Assert.That(constructor.InnerException?.Message, Is.EqualTo("constructor"));

            value = 1;
            var target = container.Resolve<Failing>();
            var method = Assert.Throws<TargetInvocationException>(() => container.Inject(target));
            Assert.That(method.InnerException?.Message, Is.EqualTo("method"));
        }

        [Test]
        public void ReentrantCreation_DoesNotOverwriteAnotherContainersArguments()
        {
            using var outer = new Container();
            using var inner = new Container();
            inner.BindInstance(99);
            outer.Bind<int>().FromMethod(context =>
            {
                if (context.ParameterInfo.Position == 0)
                    return 11;

                var nested = inner.Instantiate<Siblings>();
                Assert.That(nested.first, Is.EqualTo(99));
                return 22;
            });

            var result = outer.Instantiate<Siblings>();

            Assert.That(result.first, Is.EqualTo(11));
            Assert.That(result.second, Is.EqualTo(22));
        }

        [Test]
        public void NonLazy_WhenBuildersAreCompletedOutOfOrder_UsesBindOrder()
        {
            using var container = new Container();
            var order = new List<int>();
            var first = container.Bind<int>().FromMethod(_ => { order.Add(1); return 1; }).AsCached();
            container.Bind<string>().FromMethod(_ => { order.Add(2); return "two"; }).AsCached().NonLazy();
            first.NonLazy();
            first.NonLazy();
            container.Build();

            Assert.That(order, Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void Queue_AllowsRequeueOfCurrentObjectButRejectsPendingDuplicate()
        {
            using var container = new Container();
            var order = new List<int>();
            var other = new Queued(() => order.Add(2));
            Queued current = null;
            current = new Queued(() =>
            {
                order.Add(1);
                if (order.Count != 1)
                    return;

                Assert.Throws<ArgumentException>(() => container.AddToInjectionQueue(other));
                container.AddToInjectionQueue(current);
            });

            container.AddToInjectionQueue(current, other);
            container.Build();

            Assert.That(order, Is.EqualTo(new[] { 1, 2, 1 }));
        }

        [Test]
        public void Lookup_TracksLateBindingReparentAndDisposal()
        {
            using var first = new Container();
            using var second = new Container();
            using var middle = new Container(first);
            using var leaf = new Container(middle);
            Assert.That(leaf.TryResolve<string>().resolved, Is.False);
            first.BindInstance("first");
            second.BindInstance("second");
            Assert.That(leaf.Resolve<string>(), Is.EqualTo("first"));

            middle.SetParentContainer(second);
            Assert.That(leaf.Resolve<string>(), Is.EqualTo("second"));
            middle.BindInstance("middle");
            Assert.That(leaf.Resolve<string>(), Is.EqualTo("middle"));
            middle.Dispose();

            Assert.Throws<ObjectDisposedException>(() => leaf.Resolve<string>());
            Assert.That(leaf.Resolve<IObjectBuilder>(), Is.SameAs(leaf));
            Assert.Throws<InvalidOperationException>(() => leaf.Bind<Container>());
            Assert.Throws<InvalidOperationException>(() => leaf.Bind(typeof(IObjectBuilder)));
        }

        [Test]
        public void Subcontainer_MissingLocalBinding_DoesNotReenterParentAndCanRetry()
        {
            using var parent = new Container();
            var installs = 0;
            var recovered = false;
            parent.Bind<string>().FromSubcontainerResolve().ByMethod(child =>
            {
                installs++;
                // Ограничиваем рекурсию и при запуске теста со старым контейнером.
                if (installs > 1 && !recovered)
                    throw new InvalidOperationException("Reentered the owner.");

                if (recovered)
                    child.BindInstance("local");
            }).AsTransient();

            Assert.That(() => parent.TryResolve<string>(), Throws.Exception.With.Message.Contains("Circular dependency"));
            Assert.That(installs, Is.EqualTo(1));
            recovered = true;
            Assert.That(parent.Resolve<string>(), Is.EqualTo("local"));
            Assert.That(installs, Is.EqualTo(2));
        }

        [Test]
        public void Queue_SingleTargetCanScheduleABatchDuringInjection()
        {
            using var container = new Container();
            var order = new List<int>();
            var second = new Queued(() => order.Add(2));
            var third = new Queued(() => order.Add(3));
            var first = new Queued(() =>
            {
                order.Add(1);
                container.AddToInjectionQueue(second);
                container.AddToInjectionQueue(third);
                Assert.Throws<ArgumentException>(() => container.AddToInjectionQueue(second));
            });

            container.AddToInjectionQueue(first);
            container.Build();

            Assert.That(order, Is.EqualTo(new[] { 1, 2, 3 }));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Metadata_IsAvailableBeforeOrAfterInvokingGeneratedMembers(bool inspectFirst)
        {
            // У каждого порядка вызовов свой тип, чтобы тесты не прогревали кеш друг для друга.
            if (inspectFirst)
                VerifyMetadata(true, 1L, 2L);
            else
                VerifyMetadata(false, (short)1, (short)2);
        }

        private static void VerifyMetadata<T>(bool inspectFirst, T first, T second)
        {
            var type = typeof(GenericTarget<T>);
            var calls = new List<InjectContext>();
            using (var container = new Container())
            {
                container.Bind<T>().FromMethod(context =>
                {
                    calls.Add(context);
                    return calls.Count == 1 ? first : second;
                });

                if (inspectFirst)
                {
                    ReflectionCache.GetConstructorInjectionData(type);
                    ReflectionCache.GetMethodInjectionData(type);
                }

                var target = container.Instantiate<GenericTarget<T>>();
                container.Inject(target);
                Assert.That(target.first, Is.EqualTo(first));
                Assert.That(target.Last, Is.EqualTo(second));
            }

            var constructor = ReflectionCache.GetConstructorInjectionData(type);
            var method = ReflectionCache.GetMethodInjectionData(type);
            Assert.That(constructor.constructorInfo.DeclaringType, Is.EqualTo(type));
            Assert.That(method.methodInfo.Name, Is.EqualTo("Initialize"));
            Assert.That(calls[0].ParameterInfo, Is.SameAs(constructor.parametersInfo[0]));
            Assert.That(calls[1].ParameterInfo, Is.SameAs(method.parametersInfo[0]));
            Assert.That(calls[1].ParameterInfo.ParameterType, Is.EqualTo(typeof(T)));
        }

        [Test]
        public void ConstructorSource_TracksTypeChangesFailureAndDisposal()
        {
            using var container = new Container();
            container.BindInstance(17);
            var source = new InstanceGetterFromConstructor(container);

            object Create(Type type) => source.GetInstance(type, CreateOptions.Default, default);

            Assert.That(((Selected)Create(typeof(Selected))).value, Is.EqualTo(17));
            Assert.Throws<ArgumentException>(() => Create(typeof(IDisposable)));
            Assert.That(((Selected)Create(typeof(Selected))).value, Is.EqualTo(17));
            Assert.That(Create(typeof(Fallback)), Is.TypeOf<Fallback>());
            container.Dispose();
            Assert.Throws<ObjectDisposedException>(() => Create(typeof(Fallback)));
        }

        [Test]
        public void Batch_ListSubclassHonorsItsEnumerableOrder()
        {
            using var container = new Container();
            var calls = new List<int>();
            IEnumerable<object> targets = new ReversedTargets
            {
                new Queued(() => calls.Add(1)),
                new Queued(() => calls.Add(2))
            };

            container.Inject(targets);

            Assert.That(calls, Is.EqualTo(new[] { 2, 1 }));
        }

        [Test]
        public void Batch_TracksTypeChangesAndNestedInjection()
        {
            using var container = new Container();
            container.BindInstance(22);
            var calls = new List<int>();
            var target = new GenericTarget<int>(0);
            var first = new Queued(() =>
            {
                calls.Add(1);
                container.Inject(target);
            });
            var last = new Queued(() => calls.Add(2));

            container.Inject(new object[] { first, first, new object(), last, target, last });

            Assert.That(calls, Is.EqualTo(new[] { 1, 1, 2, 2 }));
            Assert.That(target.Last, Is.EqualTo(22));
        }

        [Test]
        public void Lookup_WhenParentsFormCycle_ThrowsAndCanRecover()
        {
            using var first = new Container();
            using var second = new Container(first);
            first.SetParentContainer(second);
            Assert.Throws<InvalidOperationException>(() => first.TryResolve<string>());
            Assert.Throws<InvalidOperationException>(() => first.GetNearestContext());
            Assert.Throws<InvalidOperationException>(() => first.GetInfoAboutNearestParentForGameObjects());

            first.SetParentContainer(null);
            Assert.That(first.GetNearestContext(), Is.Null);
            Assert.That(first.GetInfoAboutNearestParentForGameObjects().parentTransform, Is.Null);
            first.BindInstance("fixed");
            Assert.That(second.Resolve<string>(), Is.EqualTo("fixed"));
        }
    }
}
