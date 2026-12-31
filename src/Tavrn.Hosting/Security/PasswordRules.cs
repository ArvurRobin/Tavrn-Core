namespace Tavrn.Hosting.Security;

/// <summary>Which passwords people may choose, for their login and for a recovery file.</summary>
public static class PasswordRules
{
    /// <summary>Length protects better than special characters, so it is the only demand.</summary>
    public const int ShortestLength = 12;

    /// <summary>Longer than anybody types. It only stops strangers from sending huge texts.</summary>
    public const int LongestLength = 256;

    /// <summary>Tells whether someone may choose this password.</summary>
    public static bool Allows(string password)
    {
        return password.Length is >= ShortestLength and <= LongestLength;
    }
}
