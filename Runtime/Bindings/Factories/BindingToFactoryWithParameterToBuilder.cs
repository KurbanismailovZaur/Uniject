using System;
using Uniject.InstanceGetters.Factories;

namespace Uniject.Bindings.Factories
{
    public class BindingToFactoryWithParameterToBuilder<TParam, TResult, TFactory> : BindingToFactoryWithParameterBuilder<TParam, TResult, TFactory> 
        where TFactory : Factory<TParam, TResult>, new()
    {
        public BindingToFactoryWithParameterToBuilder(Container container, BindingToFactoryWithParameter<TParam, TResult, TFactory> binding) 
            : base(container, binding) { }

        public BindingToFactoryWithParameterFromBuilder<TParam, TResult, TResultConcrete, TFactory> To<TResultConcrete>() 
            where TResultConcrete : TResult
        {
            _binding.ResultConcreteType = typeof(TResultConcrete);
            return new BindingToFactoryWithParameterFromBuilder<TParam, TResult, TResultConcrete, TFactory>(_container, _binding);
        }

        public BindingToFactoryWithParameterAsBuilder<TParam, TResult, TResult, TFactory> FromMethod(
            Func<TParam, InjectContext, TResult> method)
        {
            _binding.ResultConcreteType = typeof(TResult);
            _binding.InstanceGetter = new InstanceGetterWithParameterFromMethod<TParam, TResult>(_container, method);
            return new BindingToFactoryWithParameterAsBuilder<TParam, TResult, TResult, TFactory>(_container, _binding);
        }

        public BindingToFactoryWithParameterAsBuilder<TParam, TResult, TResult, TFactory> FromComponentInNewPrefab()
        {
            return To<TResult>().FromComponentInNewPrefab();
        }

        public BindingToFactoryWithParameterAsBuilder<TParam, TResult, TResult, TFactory> FromNewComponentOnNewPrefab()
        {
            return To<TResult>().FromNewComponentOnNewPrefab();
        }

        public BindingToFactoryWithParameterAsBuilder<TParam, TResult, TResult, TFactory> FromFactory<TCustomFactory>()
            where TCustomFactory : CustomFactory<TParam, TResult>, new()
        {
            _binding.ResultConcreteType = typeof(TResult);
            _binding.InstanceGetter = new InstanceGetterWithParameterFromFactory<TParam, TResult, TCustomFactory>(_container);
            return new BindingToFactoryWithParameterAsBuilder<TParam, TResult, TResult, TFactory>(_container, _binding);
        }

        public void AsTransient() => FromComponentInNewPrefab().AsTransient();

        public void AsCached() => FromComponentInNewPrefab().AsCached();
    }
}
