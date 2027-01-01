using System.Text;

namespace Tavrn.Hosting.Security;

/// <summary>Asks the person at the console for a password, without showing it.</summary>
public static class ConsolePassword
{
    /// <param name="question">What to ask, for example "Password of the recovery file".</param>
    /// <returns>What was entered. Empty if there is nobody to ask.</returns>
    public static string Ask(string question)
    {
        // A script that hands over the password through a pipe cannot press keys.
        if (Console.IsInputRedirected)
        {
            return Console.In.ReadLine() ?? "";
        }

        Console.Error.Write(question + ": ");
        var entered = new StringBuilder();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.Error.WriteLine();
                return entered.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                entered.Length = Math.Max(0, entered.Length - 1);
            }
            else if (key.KeyChar != '\0')
            {
                entered.Append(key.KeyChar);
            }
        }
    }

    /// <summary>Asks for a new password twice, so that a slip is noticed.</summary>
    /// <returns>Nothing if it is too short or too long, or if the two differ.</returns>
    public static string? AskForNew(string question)
    {
        string password = Ask(question);
        string repeated = Ask(question + " again");
        return PasswordRules.Allows(password) && password == repeated ? password : null;
    }
}
