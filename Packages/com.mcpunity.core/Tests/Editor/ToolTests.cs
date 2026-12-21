using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace McpUnity.Tests
{
    public class ToolTests
    {
        McpDispatcher dispatcher;
        int nextId;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            dispatcher = new McpDispatcher(ToolRegistry.Discover(), new ImmediateMainThread());
            dispatcher.Access = () => AccessLevel.Full;
        }

        Dictionary<string, object> Run(string tool, string arguments = "{}")
        {
            var id = ++nextId;
            var reply = (Dictionary<string, object>)Json.Parse(dispatcher.Handle(
                "{\"jsonrpc\":\"2.0\",\"id\":" + id + ",\"method\":\"tools/call\",\"params\":{\"name\":\"" + tool + "\",\"arguments\":" + arguments + "}}"));
            return (Dictionary<string, object>)reply["result"];
        }

        static string Text(Dictionary<string, object> result)
        {
            var item = (Dictionary<string, object>)((List<object>)result["content"])[0];
            return item.TryGetValue("text", out var text) ? (string)text : string.Empty;
        }

        static Dictionary<string, object> Data(Dictionary<string, object> result)
        {
            Assert.AreEqual(false, result["isError"], Text(result));
            return (Dictionary<string, object>)Json.Parse(Text(result));
        }

        [Test]
        public void EveryDiscoveredToolHasADescriptionAndUniqueName()
        {
            var all = ToolRegistry.Discover().All.ToList();
            var tools = all.Where(t => t.Handler.Method.DeclaringType.Assembly.GetName().Name.StartsWith("McpUnity.Editor")).ToList();
            Assert.AreEqual(45, tools.Count);
            Assert.AreEqual(tools.Count, tools.Select(t => t.Name).Distinct().Count());
            Assert.IsTrue(tools.All(t => !string.IsNullOrWhiteSpace(t.Description)));
            Assert.IsTrue(tools.All(t => t.Name == t.Name.ToLowerInvariant()));
        }

        [Test]
        public void PackageVersionMatchesTheServerVersion()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(McpInfo).Assembly);
            Assert.IsNotNull(package);
            Assert.AreEqual(package.version, McpInfo.Version);
        }

        [Test]
        public void CreatesAndFindsGameObjects()
        {
            var created = Data(Run("create_gameobject", "{\"name\":\"Box\",\"primitive\":\"Cube\",\"position\":[1,2,3],\"components\":[\"Rigidbody\"]}"));
            Assert.AreEqual("Box", created["path"]);
            CollectionAssert.Contains((List<object>)created["components"], "Rigidbody");

            var found = Data(Run("find_gameobjects", "{\"component\":\"Rigidbody\"}"));
            Assert.AreEqual(1d, found["count"]);

            var transform = Data(Run("set_transform", "{\"target\":\"Box\",\"position\":[4,5,6],\"scale\":[2,2,2]}"));
            CollectionAssert.AreEqual(new object[] { 4d, 5d, 6d }, (List<object>)transform["localPosition"]);
        }

        [Test]
        public void BuildsAHierarchyAndReparents()
        {
            Run("create_gameobject", "{\"name\":\"Parent\"}");
            Run("create_gameobject", "{\"name\":\"Child\",\"parent\":\"Parent\"}");
            var tree = Data(Run("get_hierarchy", "{\"depth\":4}"));
            var json = Json.Serialize(tree);
            StringAssert.Contains("Parent/Child", json);

            Run("set_parent", "{\"target\":\"Parent/Child\"}");
            Assert.IsNotNull(GameObject.Find("Child"));
            Assert.IsNull(GameObject.Find("Child").transform.parent);
        }

        [Test]
        public void SetsSerializedProperties()
        {
            Run("create_gameobject", "{\"name\":\"Body\",\"components\":[\"Rigidbody\"]}");
            var set = Run("set_properties", "{\"target\":\"Body\",\"component\":\"Rigidbody\",\"properties\":{\"m_Mass\":4.5,\"m_UseGravity\":false}}");
            Assert.AreEqual(false, set["isError"], Text(set));
            var body = GameObject.Find("Body").GetComponent<Rigidbody>();
            Assert.AreEqual(4.5f, body.mass);
            Assert.IsFalse(body.useGravity);

            var read = Data(Run("get_properties", "{\"target\":\"Body\",\"component\":\"Rigidbody\",\"prefix\":\"m_Mass\"}"));
            StringAssert.Contains("4.5", Json.Serialize(read));
        }

        [Test]
        public void UnknownPropertiesAndObjectsReportClearErrors()
        {
            Run("create_gameobject", "{\"name\":\"Solo\"}");
            var bad = Run("set_properties", "{\"target\":\"Solo\",\"properties\":{\"nope\":1}}");
            Assert.AreEqual(true, bad["isError"]);
            StringAssert.Contains("get_properties", Text(bad));
            var missing = Run("delete_gameobject", "{\"target\":\"Ghost\"}");
            Assert.AreEqual(true, missing["isError"]);
            StringAssert.Contains("get_hierarchy", Text(missing));
        }

        [Test]
        public void DeleteIsUndoable()
        {
            Run("create_gameobject", "{\"name\":\"Temp\"}");
            Run("delete_gameobject", "{\"target\":\"Temp\"}");
            Assert.IsNull(GameObject.Find("Temp"));
            Run("undo");
            Assert.IsNotNull(GameObject.Find("Temp"));
        }

        [Test]
        public void ObjectReferencesResolveToTheExpectedComponent()
        {
            Run("create_gameobject", "{\"name\":\"Target\",\"components\":[\"Rigidbody\"]}");
            Run("create_gameobject", "{\"name\":\"Joint\",\"components\":[\"Rigidbody\",\"FixedJoint\"]}");
            var result = Run("set_properties", "{\"target\":\"Joint\",\"component\":\"FixedJoint\",\"properties\":{\"m_ConnectedBody\":\"Target\"}}");
            Assert.AreEqual(false, result["isError"], Text(result));
            Assert.AreEqual(GameObject.Find("Target").GetComponent<Rigidbody>(), GameObject.Find("Joint").GetComponent<FixedJoint>().connectedBody);
        }

        [Test]
        public void AssetPathsRejectTraversal()
        {
            Assert.Throws<McpToolException>(() => AssetPaths.Normalize("Assets/../ProjectSettings/ProjectVersion.txt"));
            Assert.Throws<McpToolException>(() => AssetPaths.Normalize("C:/Windows/system.ini"));
            Assert.AreEqual("Assets/Folder/file.txt", AssetPaths.Normalize("Assets\\Folder\\file.txt"));
        }

        [Test]
        public void WritesReadsAndDeletesATextAsset()
        {
            const string path = "Assets/McpUnityTests/Note.txt";
            try
            {
                var write = Run("write_text_asset", "{\"path\":\"" + path + "\",\"content\":\"hello\\nworld\"}");
                Assert.AreEqual(false, write["isError"], Text(write));
                Assert.AreEqual("hello\nworld", Text(Run("read_text_asset", "{\"path\":\"" + path + "\"}")));
                var found = Data(Run("find_assets", "{\"filter\":\"Note t:TextAsset\",\"folders\":[\"Assets/McpUnityTests\"]}"));
                Assert.AreEqual(1d, found["total"]);
            }
            finally
            {
                AssetDatabase.DeleteAsset("Assets/McpUnityTests");
            }
        }

        [Test]
        public void ConsoleBufferCapturesLogs()
        {
            ConsoleBuffer.Attach();
            ConsoleBuffer.Clear();
            Debug.Log("mcp-unity-test-marker");
            var logs = Data(Run("get_console_logs", "{\"contains\":\"mcp-unity-test-marker\"}"));
            Assert.AreEqual(1d, logs["matched"]);
        }

        [Test]
        public void EditorStateIsReported()
        {
            var state = Data(Run("get_editor_state"));
            Assert.AreEqual(Application.unityVersion, state["unity_version"]);
            Assert.AreEqual(false, state["playing"]);
        }

        [Test]
        public void ScreenshotReturnsAnImage()
        {
            var camera = new GameObject("Cam", typeof(Camera));
            camera.tag = "MainCamera";
            var result = Run("screenshot", "{\"width\":64,\"height\":64}");
            Assert.AreEqual(false, result["isError"], Text(result));
            var item = (Dictionary<string, object>)((List<object>)result["content"])[0];
            Assert.AreEqual("image", item["type"]);
            Assert.AreEqual("image/png", item["mimeType"]);
            Assert.Greater(((string)item["data"]).Length, 50);
            Object.DestroyImmediate(camera);
        }

        [Test]
        public void ElevatedToolsAreFlagged()
        {
            var tools = ToolRegistry.Discover().All.ToDictionary(t => t.Name);
            foreach (var name in new[] { "execute_csharp", "build_player", "add_package", "remove_package", "run_tests" })
                Assert.IsTrue(tools[name].Elevated, name);
            foreach (var name in new[] { "get_hierarchy", "list_packages", "get_build_report", "get_test_results" })
                Assert.IsFalse(tools[name].Elevated, name);
        }

        [Test]
        public void StandardAccessRefusesTheCodeRunningTools()
        {
            dispatcher.Access = () => AccessLevel.Standard;
            foreach (var tool in new[] { "execute_csharp", "build_player", "run_tests", "add_package", "remove_package" })
            {
                var result = Run(tool, "{\"code\":\"return 1;\",\"id\":\"x\",\"name\":\"x\"}");
                Assert.AreEqual(true, result["isError"], tool);
                StringAssert.Contains("Full access", Text(result), tool);
            }
            Assert.IsNull(GameObject.Find("ScriptMade"));
        }

        [Test]
        public void ReadOnlyAccessRefusesWrites()
        {
            dispatcher.Access = () => AccessLevel.ReadOnly;
            var result = Run("create_gameobject", "{\"name\":\"Nope\"}");
            Assert.AreEqual(true, result["isError"]);
            Assert.IsNull(GameObject.Find("Nope"));
            Assert.AreEqual(false, Run("get_hierarchy")["isError"]);
        }

        [Test]
        public void ExecuteCSharpReturnsAResult()
        {
            var result = Run("execute_csharp", "{\"code\":\"var n = new GameObject(\\\"ScriptMade\\\"); return n.name + ':' + (1 + 2);\"}");
            Assert.AreEqual(false, result["isError"], Text(result));
            var data = (Dictionary<string, object>)Json.Parse(Text(result));
            Assert.AreEqual("ScriptMade:3", data["result"]);
            Assert.IsNotNull(GameObject.Find("ScriptMade"));
        }

        [Test]
        public void ExecuteCSharpReportsCompileErrorsWithUserLines()
        {
            var result = Run("execute_csharp", "{\"code\":\"int a = 1;\\nint b = nope;\\nreturn a;\"}");
            Assert.AreEqual(true, result["isError"]);
            StringAssert.Contains("line 2", Text(result));
            StringAssert.Contains("nope", Text(result));
        }

        [Test]
        public void ExecuteCSharpCanUseTypesFromTheProjectAndThePackage()
        {
            var result = Run("execute_csharp", "{\"code\":\"return McpUnity.McpInfo.Version + ' ' + typeof(McpUnity.ToolRegistry).Name;\"}");
            Assert.AreEqual(false, result["isError"], Text(result));
            var data = (Dictionary<string, object>)Json.Parse(Text(result));
            Assert.AreEqual(McpInfo.Version + " ToolRegistry", data["result"]);
        }

        [Test]
        public void ExecuteCSharpReportsExceptions()
        {
            var result = Run("execute_csharp", "{\"code\":\"throw new InvalidOperationException(\\\"boom\\\");\"}");
            Assert.AreEqual(true, result["isError"]);
            StringAssert.Contains("boom", Text(result));
        }

        [Test]
        public void ExecuteCSharpReturnsUnityValuesAsData()
        {
            var result = Run("execute_csharp", "{\"code\":\"return new Vector3(1, 2, 3);\"}");
            Assert.AreEqual(false, result["isError"], Text(result));
            var data = (Dictionary<string, object>)Json.Parse(Text(result));
            CollectionAssert.AreEqual(new object[] { 1d, 2d, 3d }, (List<object>)data["result"]);
        }

        [Test]
        public void ListPackagesIncludesThisPackage()
        {
            var data = Data(Run("list_packages", "{\"filter\":\"mcpunity\"}"));
            Assert.AreEqual(1d, data["count"]);
        }

        [Test]
        public void OwnPackageCannotBeRemoved()
        {
            var result = Run("remove_package", "{\"name\":\"com.mcpunity.core\"}");
            Assert.AreEqual(true, result["isError"]);
            StringAssert.Contains("cannot remove itself", Text(result));
        }

        [Test]
        public void BuildAndTestReportsAreReadableBeforeAnyRun()
        {
            Assert.AreEqual(false, Run("get_build_report")["isError"]);
            Assert.AreEqual(false, Run("get_test_results")["isError"]);
        }

        [Test]
        public void AuditLogRecordsCalls()
        {
            Assert.IsNotNull(McpAudit.FilePath);
            McpAudit.Append(new ToolCall { Name = "audit_probe", Ok = true, Milliseconds = 7, Access = AccessLevel.Full, Arguments = "{\"x\":1}" });
            var lines = System.IO.File.ReadAllLines(McpAudit.FilePath);
            var last = (Dictionary<string, object>)Json.Parse(lines[lines.Length - 1]);
            Assert.AreEqual("audit_probe", last["tool"]);
            Assert.AreEqual("Full", last["access"]);
            Assert.AreEqual(true, last["ok"]);
        }

        [Test]
        public void GetStatsReportsGraphicsAndPerformance()
        {
            var stats = Data(Run("get_stats"));
            foreach (var key in new[] { "frame", "render_stats", "gpu", "pipeline", "memory", "system" })
                Assert.IsTrue(stats.ContainsKey(key), key);
            var gpu = (Dictionary<string, object>)stats["gpu"];
            Assert.IsTrue(gpu.ContainsKey("api"));
            Assert.IsFalse(stats.ContainsKey("scene"));
        }

        [Test]
        public void GetStatsCanCountTheScene()
        {
            Run("create_gameobject", "{\"name\":\"Cube1\",\"primitive\":\"Cube\"}");
            Run("create_gameobject", "{\"name\":\"Lamp\",\"components\":[\"Light\"]}");
            var scene = (Dictionary<string, object>)Data(Run("get_stats", "{\"include_scene\":true}"))["scene"];
            Assert.AreEqual(2d, scene["game_objects"]);
            Assert.AreEqual(1d, scene["renderers"]);
            Assert.AreEqual(12d, scene["mesh_triangles"]);
            Assert.AreEqual(1d, ((Dictionary<string, object>)scene["lights"]).Count);
        }

        [Test]
        public void ToolsThatChangeObjectsMarkThemForTheSceneView()
        {
            AiActivity.Enabled = true;
            AiActivity.Prune();
            Run("create_gameobject", "{\"name\":\"Marked\"}");
            var mark = AiActivity.Marks.FirstOrDefault(m => m.Target != null && m.Target.name == "Marked");
            Assert.IsNotNull(mark);
            Assert.AreEqual("create_gameobject", mark.Tool);
        }

        [Test]
        public void MarksAreIgnoredWhenTheFeatureIsOffOrOutsideACall()
        {
            var go = new GameObject("Outside");
            AiActivity.Enabled = true;
            AiActivity.Touch(go);
            Assert.IsFalse(AiActivity.Marks.Any(m => m.Target == go));

            AiActivity.Enabled = false;
            Run("create_gameobject", "{\"name\":\"Quiet\"}");
            Assert.IsFalse(AiActivity.Marks.Any(m => m.Target != null && m.Target.name == "Quiet"));
            AiActivity.Enabled = true;
            Object.DestroyImmediate(go);
        }

        [Test]
        public void ActivityStateFollowsTheCall()
        {
            Run("get_editor_state");
            Assert.IsTrue(AiActivity.HasHistory);
            Assert.AreEqual("get_editor_state", AiActivity.Tool);
            Assert.IsFalse(AiActivity.Busy);
            Assert.IsTrue(AiActivity.Working);
        }
    }
}
