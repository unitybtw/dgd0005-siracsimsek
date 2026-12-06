public static class SumoMode
{
    // The "dedicated" branch sets this to true. The "listen" branch keeps it false.
    // Not const on purpose: a const would make the other branch unreachable code and
    // flood the compiler with CS0162 warnings.
    public static readonly bool Dedicated = false;
    public static readonly string Label = Dedicated ? "DEDICATED SERVER" : "LISTEN SERVER";
    public static readonly string StartLabel = Dedicated ? "Start Server" : "Start Host";
    public static readonly string StopLabel = Dedicated ? "Stop Server" : "Stop Host";
}
