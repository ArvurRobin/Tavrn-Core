using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Tavrn.Hosting.Logging;

/// <summary>Switches the technical log on.</summary>
public static class TechnicalLogExtensions
{
    /// <summary>Makes the technical log the only place that log messages go to.</summary>
    /// <param name="logging">The program's logging setup.</param>
    /// <param name="folder">Where the log files are written. It must exist.</param>
    /// <param name="keepDays">Files older than this many days are deleted.</param>
    public static ILoggingBuilder AddTechnicalLog(this ILoggingBuilder logging, string folder, int keepDays)
    {
        logging.ClearProviders();

        // Created through a function, so that the program closes the log when it ends.
        logging.Services.AddSingleton<ILoggerProvider>(
            _ => new TechnicalLogProvider(folder, keepDays, TimeProvider.System));

        return logging;
    }
}
