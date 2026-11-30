using System.Threading.Tasks;
using Umpire.Kernels;
using Umpire.Messages.Contracts;
using Umpire.Vsa.Contracts.Requests;
using Umpire.Vsa.Handlers.Requests;

// A small module for the shell tests. ScannedModules does not read an assembly that references NUnit, so the
// module is in its own assembly. The module name is the last part of the namespace: Probe.
namespace Umpire.Unity.Tests.Probe {
    public sealed class ProbeModule : Module {
    }

    public sealed record PingRequest(string Text) : IRequest<PongResponse>;

    public sealed record PongResponse(string Text) : IResponse;

    sealed class PingHandler : RequestHandler<PingRequest, PongResponse> {
        public override Task<Result<PongResponse>> HandleAsync(IEnvelope<PingRequest> envelope) =>
            Task.FromResult<Result<PongResponse>>(new PongResponse("pong " + envelope.Message.Text));
    }
}

namespace System.Runtime.CompilerServices {
    static class IsExternalInit {
    }
}
