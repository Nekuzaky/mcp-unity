using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    [InitializeOnLoad]
    public static class CompileWatch
    {
        static CompileWatch()
        {
            CompilationPipeline.assemblyCompilationFinished -= Record;
            CompilationPipeline.assemblyCompilationFinished += Record;
        }

        public static void Record(string assembly, CompilerMessage[] messages)
        {
            Debug.Assert(messages != null, "a compilation reports a message list");
            if (messages == null) return;
            foreach (var message in messages)
                ConsoleBuffer.Add(message.message, string.Empty, message.type == CompilerMessageType.Error ? LogType.Error : LogType.Warning);
        }
    }
}
