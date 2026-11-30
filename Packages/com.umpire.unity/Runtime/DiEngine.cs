#if ENABLE_IL2CPP
using System;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Umpire.Unity {
    // vsa-template#458: gives a DI provider the reflection engine of Microsoft.Extensions.DependencyInjection.
    // It uses internal members of the DI package. It throws if a DI update or the linker removes them (see link.xml).
    static class DiEngine {
        public static IServiceProvider UseReflection(IServiceProvider provider) {
            var engine = typeof(ServiceProvider).Assembly
                .GetType("Microsoft.Extensions.DependencyInjection.ServiceLookup.RuntimeServiceProviderEngine")
                ?.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null)
                ?? throw new InvalidOperationException("DI RuntimeServiceProviderEngine not found: check link.xml and the DI version.");
            var field = typeof(ServiceProvider).GetField("_engine", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("DI ServiceProvider._engine not found: check the DI version.");
            field.SetValue((ServiceProvider)provider, engine);
            return provider;
        }
    }
}
#endif
