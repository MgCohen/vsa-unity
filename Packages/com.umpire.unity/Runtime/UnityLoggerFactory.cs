using System;
using Microsoft.Extensions.Logging;

namespace Umpire.Unity {
    // The logger factory of a Unity app: each logger writes to the Unity console through UnityLogProvider.
    // Umpire reads ILoggerFactory from the services, so ShellHost registers this factory.
    // It has one provider only: Microsoft.Extensions.Logging.dll is not in the package, so there is no LoggerFactory
    // that sends one log to more providers.
    public sealed class UnityLoggerFactory : ILoggerFactory {
        readonly UnityLogProvider provider = new UnityLogProvider();

        public ILogger CreateLogger(string categoryName) => provider.CreateLogger(categoryName);

        public void AddProvider(ILoggerProvider other) =>
            throw new NotSupportedException(
                "UnityLoggerFactory writes only to the Unity console. Register a different ILoggerFactory "
                + "to use a different provider.");

        public void Dispose() => provider.Dispose();
    }
}
