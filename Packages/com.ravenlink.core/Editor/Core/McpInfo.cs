namespace RavenLink
{
    public static class McpInfo
    {
        public const string Name = "ravenlink";
        public const string Title = "RavenLink";
        public const string Version = "0.3.0";
        public const string Instructions =
            "Controls the Unity Editor this server runs in. Objects are addressed by hierarchy path (Parent/Child) or by the 'id' returned from other tools; assets by project path (Assets/...). " +
            "Prefer get_hierarchy and find_gameobjects before editing, read the console with get_console_logs after changes, and call get_editor_state when a call fails: the server restarts during script compilation and when entering Play Mode. " +
            "Nothing is replaced without overwrite: true, and several objects with the same name must be addressed by id or indexed path (Name[1]). " +
            "To make several changes, send them in one run_batch call: one round trip, one undo step, nothing left half done. " +
            "When review mode is on, your scene changes wait until the user accepts or rejects them in Unity, and tools that cannot be undone are refused: get_editor_state reports the decision.";
        public static readonly string[] Protocols = { "2025-06-18", "2025-03-26", "2024-11-05" };
    }
}
