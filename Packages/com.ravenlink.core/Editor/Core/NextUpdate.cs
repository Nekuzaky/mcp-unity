using System;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    public static class NextUpdate
    {
        public static void Run(Action action)
        {
            Debug.Assert(action != null, "a deferred action is required");
            Debug.Assert(!string.IsNullOrEmpty(action.Method.Name), "the action has a method");
            EditorApplication.CallbackFunction handler = null;
            handler = () =>
            {
                EditorApplication.update -= handler;
                try { action(); }
                catch (Exception e) { McpLog.Warn("deferred action", e); }
            };
            EditorApplication.update += handler;
        }
    }
}
