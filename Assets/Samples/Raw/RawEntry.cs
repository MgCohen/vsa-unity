using System.Collections;
using UnityEngine;

namespace Raw {
    // Starts the raw sample in a scene, sends one ping and logs the reply. OnDestroy stops the app.
    public sealed class RawEntry : MonoBehaviour {
        RawSample sample;

        void Start() {
            sample = new RawSample();
            sample.Start();
            StartCoroutine(SendPing());
        }

        IEnumerator SendPing() {
            var send = sample.Ping("raw");
            yield return new WaitUntil(() => send.IsCompleted);
            Debug.Log("Raw: " + (send.IsFaulted ? send.Exception.InnerException.Message
                : send.Result.IsSuccess ? send.Result.Value.Text
                : send.Result.Error.Message));
        }

        void OnDestroy() => sample?.Stop();
    }
}
