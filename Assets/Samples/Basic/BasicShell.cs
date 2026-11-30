using System.Collections;
using Sample;
using Umpire.Messages.Contracts;
using Umpire.Unity;
using Umpire.Vsa.Composition;
using UnityEngine;

namespace Basic {
    // The basic sample: a VsaShell and one module. The module scan finds the Sample module.
    // When the app runs, the shell sends one ping through the host and logs the reply.
    public sealed class BasicShell : VsaShell {
        // The text of the reply, or the error. Null until the reply comes.
        public string Reply { get; private set; }

        protected override void OnStart() => StartCoroutine(SendPing());

        protected override void OnStop() => Debug.Log("Basic: the app stopped");

        // The app is in the state Running one frame after OnStart, so the ping waits one frame.
        IEnumerator SendPing() {
            yield return null;
            var send = Host.SendAsync(new PingRequest("basic"));
            yield return new WaitUntil(() => send.IsCompleted);
            Reply = send.IsFaulted ? send.Exception.InnerException.Message
                : send.Result.IsSuccess ? send.Result.Value.Text
                : send.Result.Error.Message;
            Debug.Log("Basic: " + Reply);
        }
    }
}
