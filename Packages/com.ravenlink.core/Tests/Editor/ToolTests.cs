using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace RavenLink.Tests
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
            var tools = all.Where(t => t.Handler.Method.DeclaringType.Assembly.GetName().Name.StartsWith("RavenLink.Editor")).ToList();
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
            const string path = "Assets/RavenLinkTests/Note.txt";
            try
            {
                var write = Run("write_text_asset", "{\"path\":\"" + path + "\",\"content\":\"hello\\nworld\"}");
                Assert.AreEqual(false, write["isError"], Text(write));
                Assert.AreEqual("hello\nworld", Text(Run("read_text_asset", "{\"path\":\"" + path + "\"}")));
                var found = Data(Run("find_assets", "{\"filter\":\"Note t:TextAsset\",\"folders\":[\"Assets/RavenLinkTests\"]}"));
                Assert.AreEqual(1d, found["total"]);
            }
            finally
            {
                AssetDatabase.DeleteAsset("Assets/RavenLinkTests");
            }
        }

        [Test]
        public void ConsoleBufferCapturesLogs()
        {
            ConsoleBuffer.Attach();
            ConsoleBuffer.Clear();
            Debug.Log("ravenlink-test-marker");
            var logs = Data(Run("get_console_logs", "{\"contains\":\"ravenlink-test-marker\"}"));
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
            var result = Run("execute_csharp", "{\"code\":\"return RavenLink.McpInfo.Version + ' ' + typeof(RavenLink.ToolRegistry).Name;\"}");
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
            var data = Data(Run("list_packages", "{\"filter\":\"ravenlink\"}"));
            Assert.AreEqual(1d, data["count"]);
        }

        [Test]
        public void OwnPackageCannotBeRemoved()
        {
            var result = Run("remove_package", "{\"name\":\"com.ravenlink.core\"}");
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

        [Test]
        public void SceneWalkVisitsObjectsDepthFirstInOrder()
        {
            Run("create_gameobject", "{\"name\":\"A\"}");
            Run("create_gameobject", "{\"name\":\"A1\",\"parent\":\"A\"}");
            Run("create_gameobject", "{\"name\":\"A1a\",\"parent\":\"A/A1\"}");
            Run("create_gameobject", "{\"name\":\"A2\",\"parent\":\"A\"}");
            Run("create_gameobject", "{\"name\":\"B\"}");
            CollectionAssert.AreEqual(new[] { "A", "A1", "A1a", "A2", "B" }, Targets.AllObjects(true).Select(g => g.name).ToArray());
        }

        [Test]
        public void InactiveObjectsAreSkippedWhenAskedTo()
        {
            Run("create_gameobject", "{\"name\":\"Off\"}");
            Run("create_gameobject", "{\"name\":\"Child\",\"parent\":\"Off\"}");
            Run("update_gameobject", "{\"target\":\"Off\",\"active\":false}");
            Assert.AreEqual(2, Targets.AllObjects(true).Count);
            Assert.AreEqual(0, Targets.AllObjects(false).Count);
        }

        [Test]
        public void HierarchyKeepsChildOrderDepthAndBudget()
        {
            Run("create_gameobject", "{\"name\":\"Root\"}");
            Run("create_gameobject", "{\"name\":\"C1\",\"parent\":\"Root\"}");
            Run("create_gameobject", "{\"name\":\"C2\",\"parent\":\"Root\"}");
            Run("create_gameobject", "{\"name\":\"G1\",\"parent\":\"Root/C1\"}");

            var full = Json.Serialize(Data(Run("get_hierarchy", "{\"root\":\"Root\",\"depth\":5}")));
            Assert.Less(full.IndexOf("\"C1\""), full.IndexOf("\"C2\""));
            StringAssert.Contains("Root/C1/G1", full);

            var shallow = Json.Serialize(Data(Run("get_hierarchy", "{\"root\":\"Root\",\"depth\":1}")));
            StringAssert.DoesNotContain("G1", shallow);
            StringAssert.Contains("children_count", shallow);

            var tiny = Data(Run("get_hierarchy", "{\"root\":\"Root\",\"depth\":5,\"max_nodes\":2}"));
            Assert.AreEqual(true, tiny["truncated"]);
        }

        [Test]
        public void AssetFoldersAreCreatedLevelByLevel()
        {
            const string path = "Assets/RavenLinkTests/Deep/Er/Still/file.txt";
            try
            {
                var write = Run("write_text_asset", "{\"path\":\"" + path + "\",\"content\":\"x\"}");
                Assert.AreEqual(false, write["isError"], Text(write));
                Assert.IsTrue(AssetDatabase.IsValidFolder("Assets/RavenLinkTests/Deep/Er/Still"));
                var folder = Run("create_folder", "{\"path\":\"Assets/RavenLinkTests/Deep/Er/Other/More\"}");
                Assert.AreEqual(false, folder["isError"], Text(folder));
                Assert.IsTrue(AssetDatabase.IsValidFolder("Assets/RavenLinkTests/Deep/Er/Other/More"));
            }
            finally
            {
                AssetDatabase.DeleteAsset("Assets/RavenLinkTests");
            }
        }

        [Test]
        public void ArrayPropertiesCanBeWrittenAndRead()
        {
            const string material = "Assets/RavenLinkTests/Arr.mat";
            try
            {
                Run("create_material", "{\"path\":\"" + material + "\"}");
                Run("create_gameobject", "{\"name\":\"Mesh\",\"primitive\":\"Cube\"}");
                var set = Run("set_properties", "{\"target\":\"Mesh\",\"component\":\"MeshRenderer\",\"properties\":{\"m_Materials\":[\"" + material + "\",\"" + material + "\"]}}");
                Assert.AreEqual(false, set["isError"], Text(set));
                Assert.AreEqual(2, GameObject.Find("Mesh").GetComponent<MeshRenderer>().sharedMaterials.Length);
            }
            finally
            {
                AssetDatabase.DeleteAsset("Assets/RavenLinkTests");
            }
        }

        [Test]
        public void ExecuteCSharpResultsAreCappedInDepthAndItems()
        {
            var many = Run("execute_csharp", "{\"code\":\"return Enumerable.Range(0, 250).ToList();\"}");
            Assert.AreEqual(false, many["isError"], Text(many));
            var list = (List<object>)((Dictionary<string, object>)Json.Parse(Text(many)))["result"];
            Assert.AreEqual(101, list.Count);
            Assert.AreEqual("...", list[100]);

            var deep = Run("execute_csharp", "{\"code\":\"var l = new List<object>{1}; for (int i = 0; i < 8; i++) l = new List<object>{l}; return l;\"}");
            Assert.AreEqual(false, deep["isError"], Text(deep));
            StringAssert.Contains("System.Collections.Generic.List", Text(deep));
        }

        [Test]
        public void IgnoredErrorsAreCountedAndReported()
        {
            var before = McpLog.IgnoredCount;
            McpLog.Expected("test place", new System.InvalidOperationException("expected failure"));
            Assert.AreEqual(before + 1, McpLog.IgnoredCount);
            StringAssert.Contains("expected failure", McpLog.LastIssue);
            var state = Data(Run("get_editor_state"));
            Assert.GreaterOrEqual((double)state["ignored_errors"], before + 1);
            StringAssert.Contains("test place", (string)state["last_issue"]);
        }

        [Test]
        public void WarningsAreLoggedOnceAndCounted()
        {
            var before = McpLog.IgnoredCount;
            var error = new System.InvalidOperationException("repeated warning " + System.Guid.NewGuid());
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("repeated warning"));
            McpLog.Warn("warn place", error);
            McpLog.Warn("warn place", error);
            Assert.AreEqual(before + 2, McpLog.IgnoredCount);
        }

        [TestCase("create_gameobject", AiActivity.Kind.Create)]
        [TestCase("instantiate_prefab", AiActivity.Kind.Create)]
        [TestCase("add_component", AiActivity.Kind.Create)]
        [TestCase("set_transform", AiActivity.Kind.Edit)]
        [TestCase("set_parent", AiActivity.Kind.Edit)]
        [TestCase("set_properties", AiActivity.Kind.Property)]
        [TestCase("delete_gameobject", AiActivity.Kind.Delete)]
        [TestCase("remove_component", AiActivity.Kind.Delete)]
        [TestCase("get_hierarchy", AiActivity.Kind.Other)]
        public void ToolsAreGroupedByKindOfAction(string tool, AiActivity.Kind expected)
        {
            Assert.AreEqual(expected, AiActivity.KindOf(tool));
        }

        [Test]
        public void CreatingAnObjectFeedsTheMarkTheTrailAndTheTicker()
        {
            AiActivity.Enabled = true;
            AiActivity.Prune();
            Run("create_gameobject", "{\"name\":\"Beam\",\"primitive\":\"Cube\",\"position\":[3,0,0]}");

            var mark = AiActivity.Marks.Last(m => !m.Ghost && m.Name == "Beam");
            Assert.AreEqual(AiActivity.Kind.Create, mark.Kind);

            var item = AiActivity.Feed.Last();
            Assert.AreEqual("create_gameobject", item.Tool);
            Assert.AreEqual("Beam", item.Target);

            var point = AiActivity.Trail.Last();
            Assert.AreEqual(AiActivity.Kind.Create, point.Kind);
            Assert.Less(Vector3.Distance(point.Position, new Vector3(3, 0, 0)), 0.01f);
        }

        [Test]
        public void SettingUpANewObjectKeepsItMarkedAsNew()
        {
            AiActivity.Enabled = true;
            Run("create_gameobject", "{\"name\":\"Fresh\",\"primitive\":\"Cube\"}");
            Run("set_properties", "{\"target\":\"Fresh\",\"component\":\"BoxCollider\",\"properties\":{\"m_IsTrigger\":true}}");
            var mark = AiActivity.Marks.Last(m => !m.Ghost && m.Name == "Fresh");
            Assert.AreEqual(AiActivity.Kind.Create, mark.Kind);
            Assert.AreEqual("create_gameobject", mark.Tool);
            Assert.AreEqual("set_properties", AiActivity.Feed.Last().Tool);
        }

        [Test]
        public void TheTrailKeepsTheOrderOfWork()
        {
            Run("create_gameobject", "{\"name\":\"First\",\"position\":[0,0,0]}");
            Run("create_gameobject", "{\"name\":\"Second\",\"position\":[5,0,0]}");
            var trail = AiActivity.Trail;
            Assert.GreaterOrEqual(trail.Count, 2);
            Assert.Less(trail[trail.Count - 2].Time, trail[trail.Count - 1].Time);
            Assert.Greater(trail[trail.Count - 1].Position.x, trail[trail.Count - 2].Position.x);
        }

        [Test]
        public void DeletingLeavesAGhostWhereTheObjectWas()
        {
            AiActivity.Enabled = true;
            Run("create_gameobject", "{\"name\":\"Doomed\",\"primitive\":\"Cube\",\"position\":[0,2,0]}");
            Run("delete_gameobject", "{\"target\":\"Doomed\"}");
            Assert.IsNull(GameObject.Find("Doomed"));
            var ghost = AiActivity.Marks.Last(m => m.Ghost);
            Assert.AreEqual(AiActivity.Kind.Delete, ghost.Kind);
            Assert.AreEqual("Doomed", ghost.Name);
            Assert.IsNull(ghost.Target);
            Assert.Less(Vector3.Distance(ghost.GhostBounds.center, new Vector3(0, 2, 0)), 0.01f);
            Assert.AreEqual("delete_gameobject", AiActivity.Feed.Last().Tool);
        }

        [Test]
        public void ReadingToolsAppearInTheTickerWithoutMarkingObjects()
        {
            var before = AiActivity.Marks.Count;
            Run("get_hierarchy");
            Assert.AreEqual("get_hierarchy", AiActivity.Feed.Last().Tool);
            Assert.AreEqual(AiActivity.Kind.Other, AiActivity.Feed.Last().Kind);
            Assert.AreEqual(before, AiActivity.Marks.Count);
        }

        [Test]
        public void TheCinematicSettingReachesTheActivityState()
        {
            var previous = McpSettings.CinematicAi;
            try
            {
                McpSettings.CinematicAi = false;
                Assert.IsFalse(AiActivity.Cinematic);
                McpSettings.CinematicAi = true;
                Assert.IsTrue(AiActivity.Cinematic);
            }
            finally
            {
                McpSettings.CinematicAi = previous;
            }
        }
    }
}
