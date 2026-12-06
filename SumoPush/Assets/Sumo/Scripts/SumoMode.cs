public static class SumoMode
{
    // The "dedicated" branch sets this to true. The "listen" branch keeps it false.
    public const bool Dedicated = false;
    public const string Label = Dedicated ? "DEDICATED SERVER" : "LISTEN SERVER";
    public const string StartLabel = Dedicated ? "Start Server" : "Start Host";
    public const string StopLabel = Dedicated ? "Stop Server" : "Stop Host";
}
