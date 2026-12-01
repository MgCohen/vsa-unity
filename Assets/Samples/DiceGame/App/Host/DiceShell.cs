using DiceGame.App.Views;
using DiceGame.Features.Counter;
using DiceGame.Plugins.Dice;
using Umpire.Kernels;
using Umpire.Unity;

namespace DiceGame.App {
    // The shell of the dice game. Put it on one GameObject of the MainMenu scene.
    // Compose gives a fixed module list: the module scan of the Editor sees each module of the project, and the dice
    // app must have the same modules in vsa-unity and in vsa-consumer-unity.
    public sealed class DiceShell : VsaShell {
        protected override AppBuilder<ShellApp> Compose(AppBuilder<ShellApp> app) =>
            app.WithModules(new FixedModules(new DicePlugin(), new CounterModule(), new DiceViewsModule()));
    }
}
