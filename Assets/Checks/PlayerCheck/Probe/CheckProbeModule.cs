using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Umpire.Kernels;
using Umpire.Markers;
using Umpire.Messages.Contracts;
using Umpire.Vsa.Contracts.Commands;
using Umpire.Vsa.Handlers.Commands;

// The module of the player check: open handlers that the scan closes over struct type arguments, and settings.
// The module name is the last part of the namespace: CheckProbe.
namespace CheckProbe {
    // Module<TSettings> adds the settings to the services as a singleton.
    public sealed class CheckProbeModule : Module<CheckProbeSettings> {
        protected override void Configure(IServiceCollection services, CheckProbeSettings settings) {
        }
    }

    public sealed class CheckProbeSettings {
        // The source of the settings. new CheckProbeSettings() gives "default".
        public string Source { get; set; } = "default";

        public int Value { get; set; }
    }

    public interface IZone {
        string Name { get; }
    }

    [AutoClose]
    public readonly struct Hand : IZone {
        public string Name => "Hand";
    }

    [AutoClose]
    public readonly struct Deck : IZone {
        public string Name => "Deck";
    }

    public sealed class Move<TZone> : ICommand<string> where TZone : struct, IZone {
        public Move(int card) => Card = card;

        public int Card { get; }
    }

    // No AOT instance of MoveHandler<Deck> is in the code: IL2CPP must make it from the scan.
    sealed class MoveHandler<TZone> : CommandHandler<Move<TZone>, string> where TZone : struct, IZone {
        public override Task<Result<string>> HandleAsync(IEnvelope<Move<TZone>> envelope) =>
            Task.FromResult<Result<string>>("moved card " + envelope.Message.Card + " to " + default(TZone).Name);
    }
}
