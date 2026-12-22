namespace RavenLink
{
    static class StatsTools
    {
        [McpTool("get_stats", "Report performance and graphics information: editor frame time, Game view render stats (draw calls, batches, triangles, set-pass calls), GPU and graphics API, render pipeline and quality settings, memory, system, and optionally counts of what the open scenes contain. Use it to judge level cost.", ReadOnly = true)]
        [McpParam("include_scene", "boolean", "Also count renderers, lights, colliders, mesh triangles and more in the open scenes (default false, can take a moment on big scenes).")]
        static object GetStats(ToolArgs a)
        {
            return GraphicsStats.Snapshot(a.Bool("include_scene"));
        }
    }
}
