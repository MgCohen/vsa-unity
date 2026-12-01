using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Umpire.Binding;
using Umpire.Kernels;
using Umpire.Messages.Contracts;
using Umpire.Vsa.Contracts.Events;
using Umpire.Vsa.Contracts.Requests;
using Umpire.Vsa.Handlers.Events;
using Umpire.Vsa.Handlers.Requests;
using Umpire.Vsa.Presenters;

// A small module for the shell tests. ScannedModules does not read an assembly that references NUnit, so the
// module is in its own assembly. The module name is the last part of the namespace: Probe.
namespace Umpire.Unity.Tests.Probe {
    // The settings tests read ProbeSettings from the services: Module<TSettings> adds the settings as a singleton.
    public sealed class ProbeModule : Module<ProbeSettings> {
        protected override void Configure(IServiceCollection services, ProbeSettings settings) {
            services.AddScoped<PingController>();
            // One FreshController for each behaviour: the module registration wins over the scene target scan.
            services.AddFactory<FreshController>();
        }
    }

    public sealed class ProbeSettings {
        // The source of the settings. new ProbeSettings() gives "default".
        public string Source { get; set; } = "default";
    }

    public sealed record PingRequest(string Text) : IRequest<PongResponse>;

    public sealed record PongResponse(string Text) : IResponse;

    public sealed record Ponged(string Text) : IntegrationEvent;

    // A request with no handler. At each app start, Umpire logs a warning about it: the log test reads that line.
    public sealed record UnhandledRequest : IRequest<PongResponse>;

    sealed class PingHandler : RequestHandler<PingRequest, PongResponse> {
        readonly IBus bus;

        public PingHandler(IBus bus) => this.bus = bus;

        public override async Task<Result<PongResponse>> HandleAsync(IEnvelope<PingRequest> envelope) {
            await bus.Publish(new Ponged(envelope.Message.Text), envelope.Cancellation);
            return new PongResponse("pong " + envelope.Message.Text);
        }
    }

    // A presenter of the app scope. It keeps the text of the last Ponged event.
    public sealed class PingPresenter : Presenter, IIntegrationEventHandler<Ponged> {
        public PingPresenter(IBus bus) : base(bus) {
        }

        public string Last { get; private set; } = "";
        public int EventThread { get; private set; } = -1;
        public bool Disposed { get; private set; }

        public Task<Result<PongResponse>> PingAsync(string text) => Bus.Publish(new PingRequest(text));

        // A change of this presenter only: Run raises Changed two times, and no event goes to the other presenters.
        public Task TouchAsync() => Run(new OpState(), () => Task.FromResult<Error>(null));

        public Task<Result<Unit>> HandleAsync(IEnvelope<Ponged> envelope) {
            Last = envelope.Message.Text;
            EventThread = Thread.CurrentThread.ManagedThreadId;
            return Task.FromResult<Result<Unit>>(Unit.Value);
        }

        protected override void Dispose(bool disposing) {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    // A view controller: a plain class that the app scope makes, with the presenter of the app scope.
    public sealed class PingController {
        public PingController(PingPresenter presenter) => Presenter = presenter;

        public PingPresenter Presenter { get; }
    }

    // A controller with no registration. The scene target scan registers it as scoped.
    public sealed class NoteController {
        public NoteController(PingPresenter presenter) => Presenter = presenter;

        public PingPresenter Presenter { get; }
    }

    // A controller that the module registers with a factory.
    public sealed class FreshController {
    }
}

namespace System.Runtime.CompilerServices {
    static class IsExternalInit {
    }
}
