using Umpire.Kernels;

namespace Umpire.Unity {
    // A source of module settings in code. WithUnitySettings finds each concrete derived class in the assembly of the
    // module and in the shell assembly, and asks them in name order, after the settings assets. The first source that
    // gives settings wins. A derived class needs a public constructor with no parameters.
    public abstract class UnitySettings : ISettingsProvider {
        // Returns the settings of the module, or null if this source has none.
        public abstract TSettings Get<TSettings>(Module module) where TSettings : class, new();
    }
}
