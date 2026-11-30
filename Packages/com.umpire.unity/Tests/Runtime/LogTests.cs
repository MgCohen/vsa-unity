using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Umpire.Unity.Tests {
    // The Unity logger: the Umpire logs of the app go to the Unity console.
    public sealed class LogTests {
        [TearDown]
        public void DestroyTheShells() => Shells.DestroyAll();

        [Test]
        public void An_Umpire_log_line_goes_to_the_Unity_console() {
            // The start check of Umpire logs a warning for UnhandledRequest of the probe module.
            LogAssert.Expect(LogType.Warning, new Regex(
                @"^\[Umpire\.Messages\] Umpire\.Unity\.Tests\.Probe\.UnhandledRequest has no handler"));

            Shells.Start();
        }
    }
}
