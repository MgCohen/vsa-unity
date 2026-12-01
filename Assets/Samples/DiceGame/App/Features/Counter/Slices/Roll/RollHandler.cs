using System.Threading.Tasks;
using DiceGame.Features.Counter.Domain;
using DiceGame.Plugins.Dice.Contracts.Commands;
using Umpire.Messages.Contracts;
using Umpire.Vsa.Handlers.Requests;
using Umpire.Vsa.Infrastructure;

namespace DiceGame.Features.Counter.Slices.Roll {
    sealed class RollHandler : RequestHandler<RollRequest, RollResponse> {
        const int Sides = 6;

        readonly IBus bus;
        readonly IRepository<RollLog, int> logs;

        public RollHandler(IBus bus, IRepository<RollLog, int> logs) {
            this.bus = bus;
            this.logs = logs;
        }

        public override async Task<Result<RollResponse>> HandleAsync(IEnvelope<RollRequest> envelope) {
            var roll = await bus.Publish(new RollDice(Sides), envelope.Cancellation);
            if (!roll.IsSuccess) {
                return roll.Error;
            }
            var log = await logs.GetAsync(RollLog.OnlyId, envelope.Cancellation) ?? RollLog.Start();
            log.Add(roll.Value);
            logs.Add(log);
            await logs.SaveChangesAsync(envelope.Cancellation);
            return new RollResponse(log.Last, log.Count);
        }
    }
}
