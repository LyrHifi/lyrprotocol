namespace LyrHifi.Protocol.Lms;

/// <summary>What an <c>audg</c> is, once the volumes sent to LMS are taken into account.</summary>
public enum Audg
{
    /// <summary>A volume LMS sets: none of those sent, or older than every one waiting.</summary>
    Command,

    /// <summary>LMS took a volume sent before the latest one, or repeats the last one it took.</summary>
    Echo,

    /// <summary>LMS took the latest volume sent.</summary>
    Confirmation,
}
