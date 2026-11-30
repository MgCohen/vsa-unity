using System.Collections;
using NUnit.Framework;
using Umpire.Unity;
using UnityEngine;
using UnityEngine.TestTools;

namespace Basic.Tests {
    // Level 3: the basic sample starts, handles one request, logs the reply and stops.
    public sealed class BasicSampleTests {
        const float WaitSeconds = 10;

        [UnityTest]
        public IEnumerator The_basic_shell_gets_the_reply_of_its_ping() {
            var go = new GameObject("Shell");
            var shell = go.AddComponent<BasicShell>();
            var end = Time.realtimeSinceStartup + WaitSeconds;
            while (shell.Reply == null && Time.realtimeSinceStartup < end) {
                yield return null;
            }
            var reply = shell.Reply;
            Object.Destroy(go);
            yield return null;

            Assert.That(reply, Is.EqualTo("pong basic"));
            Assert.That(Shell.AppIsRunning, Is.False, "Destroy stops the app.");
        }
    }
}
