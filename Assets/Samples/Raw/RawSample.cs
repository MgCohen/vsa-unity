using System.Threading.Tasks;
using Sample;
using Umpire.Kernels;
using Umpire.Messages.Contracts;
using Umpire.Vsa.Composition;

namespace Raw {
    // The app class of the raw sample: the VSA kernel, no Unity code.
    public sealed class RawApp : App<VsaKernel> {
    }

    // Raw Umpire in Unity: the template chain over LocalHost, with no com.umpire.unity code.
    // The same lines run in a .NET console app.
    public sealed class RawSample {
        readonly LocalHost host = new LocalHost();
        RawApp app;

        public AppState State => app != null ? app.State : AppState.Stopped;

        // FixedModules, because the module scan of the Editor sees each module of the project.
        public void Start() =>
            app = AppBuilder<RawApp>.WithHost(host).WithModules(new FixedModules(new SampleModule())).Run();

        public Task<Result<PongResponse>> Ping(string text) => host.SendAsync(new PingRequest(text));

        public void Stop() => app?.Stop();
    }
}
