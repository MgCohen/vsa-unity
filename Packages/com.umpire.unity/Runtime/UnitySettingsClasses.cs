using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Umpire.Kernels;
using Module = Umpire.Kernels.Module;

namespace Umpire.Unity {
    // Asks the UnitySettings classes of the assembly of the module and of the extra assemblies, in name order.
    // The chain makes the providers before the module scan, so the provider finds the classes when Get runs.
    sealed class UnitySettingsClasses : ISettingsProvider {
        readonly Assembly[] extra;
        readonly Dictionary<Assembly, Type[]> classes = new Dictionary<Assembly, Type[]>();
        readonly Dictionary<Type, UnitySettings> instances = new Dictionary<Type, UnitySettings>();

        internal UnitySettingsClasses(IEnumerable<Assembly> extra) =>
            this.extra = extra?.Where(assembly => assembly != null).ToArray() ?? new Assembly[0];

        public TSettings Get<TSettings>(Module module) where TSettings : class, new() {
            var types = extra.Prepend(module.GetType().Assembly)
                .Distinct()
                .SelectMany(ClassesOf)
                .Distinct()
                .OrderBy(type => type.FullName, StringComparer.Ordinal);
            foreach (var type in types) {
                var settings = InstanceOf(type).Get<TSettings>(module);
                if (settings != null) {
                    return settings;
                }
            }
            return null;
        }

        Type[] ClassesOf(Assembly assembly) {
            if (!classes.TryGetValue(assembly, out var found)) {
                found = TypesOf(assembly)
                    .Where(type => type.IsClass && !type.IsAbstract && type.IsSubclassOf(typeof(UnitySettings)))
                    .ToArray();
                classes[assembly] = found;
            }
            return found;
        }

        UnitySettings InstanceOf(Type type) {
            if (!instances.TryGetValue(type, out var instance)) {
                instance = (UnitySettings)Activator.CreateInstance(type);
                instances[type] = instance;
            }
            return instance;
        }

        static IEnumerable<Type> TypesOf(Assembly assembly) {
            try {
                return assembly.GetTypes();
            } catch (ReflectionTypeLoadException e) {
                return e.Types.Where(type => type != null);
            }
        }
    }
}
