using System.Collections;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Umpire.Kernels;
using Umpire.Unity.Tests.Probe;
using Umpire.Vsa.Composition;
using UnityEngine;
using UnityEngine.TestTools;

namespace Umpire.Unity.Tests {
    // The basic shell: the template chain over LocalHost, with ScannedModules and no Unity links.
    public sealed class ShellTests {
        [TearDown]
        public void DestroyTheShells() => Shells.DestroyAll();

        [UnityTest]
        public IEnumerator Auto_start_starts_the_app_in_Start() {
            var starts = ProbeShell.Starts;
            var shell = Shells.Add();

            Assert.That(shell.IsRunning, Is.False, "Awake does not start the app.");
            yield return null;

            Assert.That(shell.IsRunning, Is.True);
            Assert.That(Shell.AppIsRunning, Is.True);
            Assert.That(Shell.Owner, Is.SameAs(shell));
            Assert.That(ProbeShell.Starts, Is.EqualTo(starts + 1));
        }

        [UnityTest]
        public IEnumerator Without_auto_start_the_app_waits_for_StartApp() {
            var shell = Shells.Add(autoStart: false);
            yield return null;

            Assert.That(shell.IsRunning, Is.False);
            Assert.That(Shell.Services, Is.Null);

            shell.StartApp();

            Assert.That(shell.IsRunning, Is.True);
        }

        [Test]
        public void Shell_Services_gives_the_services_of_the_app() {
            Shells.Start("-batchmode", "--Probe:Value=42");

            var arguments = Shell.Services.GetRequiredService<HostArguments>();

            Assert.That(arguments["Probe:Value"], Is.EqualTo("42"));
            Assert.That(arguments["batchmode"], Is.Null);
            Assert.That(Shell.Services.GetRequiredService<AppTypes>().Modules, Has.Some.InstanceOf<ProbeModule>());
        }

        [UnityTest]
        public IEnumerator A_request_through_the_host_runs_in_the_app() {
            var shell = Shells.Start();

            var send = shell.Host.SendAsync(new PingRequest("hi"));
            yield return new WaitUntil(() => send.IsCompleted);

            Assert.That(send.Result.IsSuccess, Is.True, send.Result.Error?.Message);
            Assert.That(send.Result.Value.Text, Is.EqualTo("pong hi"));
        }

        [Test]
        public void StopApp_stops_the_app() {
            var stops = ProbeShell.Stops;
            var shell = Shells.Start();

            shell.StopApp();

            Assert.That(shell.IsRunning, Is.False);
            Assert.That(Shell.AppIsRunning, Is.False);
            Assert.That(Shell.Services, Is.Null);
            Assert.That(shell.Host, Is.Null);
            Assert.That(ProbeShell.Stops, Is.EqualTo(stops + 1));
        }

        [Test]
        public void StartApp_after_StopApp_gives_a_new_app() {
            var shell = Shells.Start();
            var services = Shell.Services;
            var host = shell.Host;

            shell.StopApp();
            shell.StartApp();

            Assert.That(shell.IsRunning, Is.True);
            Assert.That(Shell.Services, Is.Not.Null.And.Not.SameAs(services));
            Assert.That(shell.Host, Is.Not.Null.And.Not.SameAs(host));
        }

        [Test]
        public void StartApp_on_a_running_app_does_nothing() {
            var shell = Shells.Start();
            var services = Shell.Services;

            shell.StartApp();

            Assert.That(Shell.Services, Is.SameAs(services));
        }

        [Test]
        public void The_destroy_of_the_shell_stops_the_app() {
            var shell = Shells.Start();

            Object.DestroyImmediate(shell.gameObject);

            Assert.That(Shell.AppIsRunning, Is.False);
            Assert.That(Shell.Owner, Is.Null);
            Assert.That(Shell.Services, Is.Null);
        }

        [Test]
        public void A_second_shell_does_nothing() {
            var first = Shells.Start();
            var services = Shell.Services;

            var second = Shells.Add();
            second.StartApp();

            Assert.That(Shell.Owner, Is.SameAs(first));
            Assert.That(second.enabled, Is.False);
            Assert.That(second.IsRunning, Is.False);
            Assert.That(Shell.Services, Is.SameAs(services));
        }

        [Test]
        public void The_shell_has_the_lifetime_of_the_Unity_app() {
            var parent = new GameObject("Parent");
            var shell = Shells.Add(parent: parent.transform);

            Assert.That(shell.transform.parent, Is.Null);
            Assert.That(shell.gameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"));
            Object.DestroyImmediate(parent);
        }
    }

    static class Shells {
        // Adds a shell and starts its app at once, without the wait for Start.
        internal static ProbeShell Start(params string[] arguments) {
            var shell = Add(arguments: arguments);
            shell.StartApp();
            return shell;
        }

        internal static ProbeShell Add(bool autoStart = true, Transform parent = null, string[] arguments = null) {
            var go = new GameObject("Shell");
            go.SetActive(false);
            if (parent != null) {
                go.transform.SetParent(parent);
            }
            var shell = go.AddComponent<ProbeShell>();
            shell.AutoStartApp = autoStart;
            shell.Arguments = arguments;
            go.SetActive(true);
            return shell;
        }

        internal static void DestroyAll() {
            foreach (var shell in Object.FindObjectsByType<Shell>(FindObjectsInactive.Include)) {
                Object.DestroyImmediate(shell.gameObject);
            }
        }
    }
}
