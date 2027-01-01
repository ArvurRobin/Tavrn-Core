namespace Tavrn.Hosting.Updates;

/// <summary>A program that the starter has started.</summary>
internal interface IRunningProgram : IDisposable
{
    /// <summary>Ends with the exit code of the program.</summary>
    Task<int> Exit { get; }

    /// <summary>Lets people in.</summary>
    void Open();

    /// <summary>Asks the program to end.</summary>
    void RequestStop();

    /// <summary>Ends the program and everything it has started.</summary>
    void Kill();
}
