# Dice sample

Off: Unity does not compile a folder whose name ends with `~`. The dice sample comes back as the standard sample with issue #93. It needs the views (#87) and the factories (#88).

| Folder | Contains |
|---|---|
| `App/` | The modules of the game and `DiceShell` |
| `Views/` | The uGUI views and the roll list |
| `Definition/` | `DiceArchitecture` and its rules. Off until #92 |
| `Scenes/` | `MainMenu.unity`, `DiceGame.unity` |
| `Tests/` | The PlayMode tests of the game |

vsa-consumer-unity keeps a copy of this sample. vsa-unity is the source. The two copies must behave the same.
