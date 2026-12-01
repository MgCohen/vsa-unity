using System;
using System.Collections.Generic;
using Umpire.Binding;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Umpire.Unity {
    // Binds the bound behaviours (Bound<T>, PresenterComponent<T>) of the loaded scenes through the binder of the
    // app scope. A target comes from its factory, else from the app scope: one presenter or controller for each app.
    // It binds each loaded scene at the app start, and each scene that loads after that. Unity raises sceneLoaded
    // after Awake and before Start, so a behaviour has its target in Start. A behaviour that has a target already
    // (Bind, a prefab factory) keeps it.
    // Dispose runs at the app stop: the behaviours that it bound release their targets, because the app scope
    // disposes them.
    sealed class SceneBinder : IDisposable {
        readonly IBinder binder;
        readonly List<(IBoundBehaviour Behaviour, object Target)> bound = new();

        public SceneBinder(IBinder binder) {
            this.binder = binder ?? throw new ArgumentNullException(nameof(binder));
            SceneManager.sceneLoaded += OnSceneLoaded;
            for (var i = 0; i < SceneManager.sceneCount; i++) {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded) {
                    BindScene(scene);
                }
            }
            if (Shell.Owner != null) {
                BindScene(Shell.Owner.gameObject.scene);
            }
        }

        public void Dispose() {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            foreach (var (behaviour, target) in bound) {
                if (behaviour as UnityEngine.Object != null) {
                    behaviour.ReleaseTarget(target);
                }
            }
            bound.Clear();
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => BindScene(scene);

        // Also inactive behaviours: they have their target when they become active.
        void BindScene(Scene scene) {
            if (!scene.IsValid()) {
                return;
            }
            foreach (var root in scene.GetRootGameObjects()) {
                foreach (var behaviour in root.GetComponentsInChildren<IBoundBehaviour>(true)) {
                    if (behaviour.BoundTarget != null) {
                        continue;
                    }
                    try {
                        binder.Bind(behaviour);
                        bound.Add((behaviour, behaviour.BoundTarget));
                    } catch (Exception e) {
                        Debug.LogException(e, behaviour as UnityEngine.Object);
                    }
                }
            }
        }
    }
}
