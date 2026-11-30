namespace Umpire.Unity.Tests {
    // The shell of the tests. It counts the app hooks.
    public sealed class ProbeShell : VsaShell {
        public static int Starts;
        public static int Stops;

        protected override void OnStart() => Starts++;

        protected override void OnStop() => Stops++;
    }
}
