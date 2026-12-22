using System;
using System.Collections.Generic;

namespace RavenLink
{
    static class ExecutionTools
    {
        [McpTool("execute_csharp", "Compile and run C# inside the Editor and return its result. The code is the body of 'static object Run()': use 'return value;' to send something back. UnityEngine, UnityEditor, System, System.IO, System.Linq and System.Collections.Generic are imported. Compile errors come back with line numbers relative to your code. Needs Full access.", Elevated = true, Destructive = true)]
        [McpParam("code", "string", "Statements to run, for example: return Selection.activeGameObject?.name;", true)]
        [McpParam("usings", "array", "Extra namespaces to import, for example [\"UnityEngine.UI\"].")]
        static object ExecuteCSharp(ToolArgs a)
        {
            var usings = new List<string>();
            var list = a.List("usings");
            if (list != null)
                foreach (var item in list) usings.Add(Convert.ToString(item));
            return ScriptRunner.Run(a.RequireStr("code"), usings);
        }
    }
}
