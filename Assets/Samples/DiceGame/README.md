# Dice sample

The standard sample of vsa-unity. The package is developed against it, and `run-tests.ps1` runs its PlayMode test before each tag.

| Folder | Assembly | Contains |
|---|---|---|
| `App/` | `DiceGame` | The modules of the game: `Features/Counter`, `Plugins/Dice`. No Unity code |
| `App/Host/` | `DiceGame.Host` | `DiceShell`. Its `Compose` gives the fixed module list |
| `Views/` | `DiceGame.Views` | The uGUI views, the roll list and `DiceViewsModule` |
| `Definition~/` | None (off) | `DiceArchitecture` and its rules. Off until #92 |
| `Scenes/` | | `MainMenu.unity` (with the shell), `DiceGame.unity` |
| `Tests/` | `DiceGame.PlayTests` | The PlayMode test: menu, Start, two rolls |

`DiceShell` gives a fixed module list, because the module scan of the Editor sees each module of the project. So the dice app has the same modules in each project.

vsa-consumer-unity keeps a copy of this folder. vsa-unity is the source. The two copies must behave the same.
