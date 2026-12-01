using System;
using System.Collections.Generic;
using Umpire.Kernels;
using UnityEngine;

namespace Umpire.Unity {
    // The shell of an Umpire app over a kernel. It is the entry of the app, as Program.cs is for a .NET app: it owns
    // the builder chain. The kernel selects the architecture (VsaKernel gives VsaArchitecture).
    //   public sealed class GameShell : VsaShell { protected override void OnStart() { } }
    // Compose adds links to the chain, for example WithModules or WithServices. The default chain has
    // WithUnitySettings: the settings assets of the shell, then the UnitySettings classes. Compose can replace it.
    public abstract class Shell<TKernel> : Shell, IAppEntry<TKernel> where TKernel : Kernel, new() {
        protected virtual AppBuilder<ShellApp> Compose(AppBuilder<ShellApp> app) => app;

        protected virtual void OnStart() {
        }

        protected virtual void OnStop() {
        }

        private protected sealed override void RunApp(LocalHost host) =>
            Compose(AppBuilder<ShellApp>.WithHost(host)
                .WithApp(() => new ShellApp(this))
                .WithUnitySettings(SettingsAssets, GetType().Assembly)).Run();

        // The app class of the shell. Each hook goes to the shell.
        protected sealed class ShellApp : App<TKernel>, IShellApp {
            readonly Shell<TKernel> shell;

            internal ShellApp(Shell<TKernel> shell) => this.shell = shell;

            IServiceProvider IShellApp.Services => Services;

            protected override void OnStart() {
                shell.Attach(this);
                shell.OnStart();
            }

            protected override void OnStop() {
                try {
                    shell.OnStop();
                } finally {
                    shell.Detach();
                }
            }
        }
    }

    // The part of the shell that does not know the kernel. Put one shell on a GameObject of the first scene.
    // Awake claims the app slot: the shell has the lifetime of the Unity app (DontDestroyOnLoad), a scene change does
    // not stop it, and a second shell does nothing. If "Auto-start app" is on, Start starts the app, after each Awake.
    // StartApp after StopApp makes a new host, new services and a new app. OnDestroy stops the app.
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public abstract class Shell : MonoBehaviour {
        static Shell owner;
        static IShellApp current;

        [SerializeField, Tooltip("Starts the app in Start. If off, call StartApp.")]
        bool autoStartApp = true;

        [SerializeField, Tooltip("The arguments of the host, for example --Key=Value.")]
        string[] arguments = Array.Empty<string>();

        [SerializeField, Tooltip("The module settings assets. The first asset for a module wins.")]
        List<ModuleSettingsAsset> settingsAssets = new List<ModuleSettingsAsset>();

        IShellApp app;
        LocalHost host;
        ShellHost starting;
        SceneBinder scenes;

        // The shell that owns the app, else null.
        public static Shell Owner => owner;

        // The services of the app that runs now, else null.
        public static IServiceProvider Services => current?.Services;

        // True while the app of the owner shell runs.
        public static bool AppIsRunning => current != null && current.State == AppState.Running;

        public bool AutoStartApp {
            get => autoStartApp;
            set => autoStartApp = value;
        }

        public string[] Arguments {
            get => arguments;
            set => arguments = value ?? Array.Empty<string>();
        }

        // The module settings assets. The next StartApp reads them: a change has no effect on a running app.
        public List<ModuleSettingsAsset> SettingsAssets => settingsAssets;

        // The host of the app that runs now, else null. Send a request with host.SendAsync(request).
        public LocalHost Host => IsRunning ? host : null;

        // The state of the app of this shell: Stopped before the first start and after a stop.
        public AppState State => app != null ? app.State : AppState.Stopped;

        public bool IsRunning => State == AppState.Running;

        // Starts a new app. If the app runs, or this shell does not own the app slot, it does nothing.
        public void StartApp() {
            if (owner != this || IsRunning) {
                return;
            }
            Run();
        }

        // Stops the app. StartApp can start a new app.
        public void StopApp() {
            var stopped = app;
            if (owner != this || stopped == null) {
                return;
            }
            app = null;
            host = null;
            try {
                stopped.Stop();
            } finally {
                if (current == stopped) {
                    current = null;
                }
            }
        }

        // Runs the builder chain over a new host. A failed run disposes the host and throws.
        private protected abstract void RunApp(LocalHost host);

        // The app calls it in its OnStart, so Shell.Services works in the OnStart hook of the shell.
        // The host has started its app scope, so the scene binder binds the loaded scenes before the hook.
        internal void Attach(IShellApp started) {
            app = started;
            host = starting;
            current = started;
            scenes = new SceneBinder(starting.Binder);
        }

        // The app calls it in its OnStop, before the app scope ends: the bound behaviours release their targets.
        internal void Detach() {
            var stopped = scenes;
            scenes = null;
            stopped?.Dispose();
        }

        void Run() {
            starting = new ShellHost(arguments, GetType().Assembly);
            try {
                RunApp(starting);
            } catch {
                if (app != null && app.State != AppState.Running) {
                    Detach();
                    current = current == app ? null : current;
                    app = null;
                    host = null;
                }
                throw;
            } finally {
                starting = null;
            }
        }

        void Awake() {
            if (owner != null) {
                enabled = false;
                return;
            }
            owner = this;
            if (transform.parent != null) {
                transform.SetParent(null);
            }
            DontDestroyOnLoad(gameObject);
        }

        void Start() {
            if (autoStartApp) {
                StartApp();
            }
        }

        void OnDestroy() {
            if (owner != this) {
                return;
            }
            try {
                StopApp();
            } finally {
                owner = null;
            }
        }

        // Without a domain reload (Enter Play Mode Options), the static fields keep their values.
        // The name is not Reset, because Unity sends a Reset message when a component is added in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearStatics() {
            owner = null;
            current = null;
        }
    }

    // The part of a running shell app that the shell reads.
    interface IShellApp : IApp {
        IServiceProvider Services { get; }
    }
}
