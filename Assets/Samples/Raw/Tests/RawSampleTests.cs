using System.Collections;
using NUnit.Framework;
using Umpire.Kernels;
using UnityEngine;
using UnityEngine.TestTools;

namespace Raw.Tests {
    // Level 1: raw Umpire runs in Unity with no com.umpire.unity code.
    public sealed class RawSampleTests {
        const float WaitSeconds = 10;

        [UnityTest]
        public IEnumerator The_raw_app_answers_a_ping_over_LocalHost() {
            var sample = new RawSample();
            sample.Start();
            Assert.That(sample.State, Is.EqualTo(AppState.Running));

            var send = sample.Ping("raw");
            var end = Time.realtimeSinceStartup + WaitSeconds;
            while (!send.IsCompleted && Time.realtimeSinceStartup < end) {
                yield return null;
            }
            sample.Stop();

            Assert.That(send.IsCompleted, Is.True, "No reply in 10 s.");
            Assert.That(send.Result.Value.Text, Is.EqualTo("pong raw"));
            Assert.That(sample.State, Is.EqualTo(AppState.Stopped));
        }
    }
}
