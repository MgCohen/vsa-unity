using System.Threading.Tasks;
using DiceGame.Features.Counter.Slices.GetCount;
using DiceGame.Features.Counter.Slices.Roll;
using Umpire.Messages.Contracts;
using Umpire.Vsa.Presenters;

namespace DiceGame.Features.Counter.Presenters {
    public sealed class CounterPresenter : Presenter {
        public CounterPresenter(IBus bus) : base(bus) {
        }

        public int Count { get; private set; }

        public int Last { get; private set; }

        public OpState Load { get; } = new OpState();

        public OpState Roll { get; } = new OpState();

        public Task LoadAsync() => Run(Load, async () => {
            var result = await Bus.Publish(new GetCountRequest());
            if (result.IsSuccess) {
                Count = result.Value.Count;
                Last = result.Value.Last;
            }
            return result.Error;
        });

        public Task RollAsync() => Run(Roll, async () => {
            var result = await Bus.Publish(new RollRequest());
            if (result.IsSuccess) {
                Count = result.Value.Count;
                Last = result.Value.Value;
            }
            return result.Error;
        });
    }
}
