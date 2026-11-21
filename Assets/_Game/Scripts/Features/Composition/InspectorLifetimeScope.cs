using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace NightHotel.Features.Composition
{
    public abstract class InspectorLifetimeScope : LifetimeScope
    {
        [SerializeField] private List<Component> registeredComponents = new();

        protected sealed override void Configure(IContainerBuilder builder)
        {
            RegisterInspectorComponents(builder);
            ConfigureServices(builder);
        }

        protected abstract void ConfigureServices(IContainerBuilder builder);

        private void RegisterInspectorComponents(IContainerBuilder builder)
        {
            var registeredTypes = new HashSet<Type>();

            foreach (var component in registeredComponents)
            {
                if (component == null)
                {
                    throw new InvalidOperationException($"{name}: the Registered Components list has an empty entry.");
                }

                var componentType = component.GetType();
                if (!registeredTypes.Add(componentType))
                {
                    throw new InvalidOperationException($"{name}: {componentType.Name} is in the Registered Components list more than once.");
                }

                builder.RegisterInstance(component, componentType);
                builder.RegisterBuildCallback(resolver => resolver.Inject(component));
            }
        }
    }
}