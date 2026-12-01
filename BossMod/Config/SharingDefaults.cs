namespace BossMod;

public static class SharingDefaults
{
    public const int Version = 1;

    // Promote the old summary-sharing default once; never undo an explicit opt-out or a later change.
    public static bool Apply(ref bool sharing, ref bool complete, bool sharingDecided, bool completeDecided, ref int version)
    {
        if (version >= Version)
            return false;
        if ((!sharingDecided || sharing) && (!completeDecided || complete))
            sharing = complete = true;
        version = Version;
        return true;
    }
}
