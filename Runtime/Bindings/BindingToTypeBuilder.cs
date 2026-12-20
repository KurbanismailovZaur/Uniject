namespace Uniject.Bindings
{
    public class BindingToTypeBuilder
    {
        protected readonly Container _container;
        protected readonly BindingToType _binding;

        public BindingToTypeBuilder(Container container, BindingToType binding)
        {
            _container = container;
            _binding = binding;
        }

        private protected BindingToTypeAsBuilder UseConstructor(System.Type concreteType)
        {
            _binding.ConfigureConstructor(concreteType, _binding.Scope);
            return new BindingToTypeAsBuilder(_container, _binding);
        }

        private protected BindingToTypeNonLazyBuilder UseTransientConstructor(System.Type concreteType)
        {
            _binding.ConfigureConstructor(concreteType, Scope.Transient);
            return new BindingToTypeNonLazyBuilder(_container, _binding);
        }

        private protected BindingToTypeCachedBuilder UseCachedConstructor(System.Type concreteType)
        {
            _binding.ConfigureConstructor(concreteType, Scope.Cached);
            return new BindingToTypeCachedBuilder(_container, _binding);
        }
    }
}