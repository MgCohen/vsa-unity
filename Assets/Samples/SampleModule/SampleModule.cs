using System.Threading;
using System.Threading.Tasks;
using Umpire.Kernels;
using Umpire.Messages.Contracts;
using Umpire.Vsa.Contracts.Events;
using Umpire.Vsa.Contracts.Requests;
using Umpire.Vsa.Handlers.Events;
using Umpire.Vsa.Handlers.Requests;
using Umpire.Vsa.Presenters;

// One plain VSA module, with no engine code. The Raw and Basic samples run it.
// The module name is the last part of the namespace: Sample.
namespace Sample {
    public sealed class SampleModule : Module {
    }

    public sealed record PingRequest(string Text) : IRequest<PongResponse>;

    public sealed record PongResponse(string Text) : IResponse;

    public sealed record Ponged(string Text) : IntegrationEvent;

    sealed class PingHandler : RequestHandler<PingRequest, PongResponse> {
        readonly IBus bus;

        public PingHandler(IBus bus) => this.bus = bus;

        public override async Task<Result<PongResponse>> HandleAsync(IEnvelope<PingRequest> envelope) {
            await bus.Publish(new Ponged(envelope.Message.Text), envelope.Cancellation);
            return new PongResponse("pong " + envelope.Message.Text);
        }
    }

    public sealed class PingPresenter : Presenter, IIntegrationEventHandler<Ponged> {
        public PingPresenter(IBus bus) : base(bus) {
        }

        public string Last { get; private set; } = "";
        public int EventThread { get; private set; } = -1;

        public Task<Result<PongResponse>> PingAsync(string text) => Bus.Publish(new PingRequest(text));

        public Task<Result<Unit>> HandleAsync(IEnvelope<Ponged> envelope) {
            Last = envelope.Message.Text;
            EventThread = Thread.CurrentThread.ManagedThreadId;
            return Task.FromResult<Result<Unit>>(Unit.Value);
        }
    }
}

namespace System.Runtime.CompilerServices {
    static class IsExternalInit {
    }
}
