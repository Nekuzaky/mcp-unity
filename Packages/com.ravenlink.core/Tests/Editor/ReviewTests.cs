using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RavenLink.Tests
{
    public class ReviewTests
    {
        const string Folder = "Assets/RavenLinkTests";

        McpDispatcher dispatcher;
        bool reviewing;
        int nextId;

        [SetUp]
        public void SetUp()
        {
            McpReview.Accept();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            dispatcher = new McpDispatcher(ToolRegistry.Discover(), new ImmediateMainThread());
            dispatcher.Access = () => AccessLevel.Full;
            dispatcher.Reviewing = () => reviewing;
            reviewing = true;
        }

        [TearDown]
        public void TearDown()
        {
            McpReview.Accept();
            AssetDatabase.DeleteAsset(Folder);
        }

        Dictionary<string, object> Run(string tool, string arguments)
        {
            var id = ++nextId;
            var reply = (Dictionary<string, object>)Json.Parse(dispatcher.Handle(
                "{\"jsonrpc\":\"2.0\",\"id\":" + id + ",\"method\":\"tools/call\",\"params\":{\"name\":\"" + tool + "\",\"arguments\":" + arguments + "}}"));
            return (Dictionary<string, object>)reply["result"];
        }

        static string Text(Dictionary<string, object> result)
        {
            return string.Join("\n", ((List<object>)result["content"]).Cast<Dictionary<string, object>>().Select(i => i.TryGetValue("text", out var text) ? (string)text : string.Empty));
        }

        string Ok(string tool, string arguments)
        {
            var result = Run(tool, arguments);
            Assert.AreEqual(false, result["isError"], Text(result));
            return Text(result);
        }

        string Refused(string tool, string arguments)
        {
            var result = Run(tool, arguments);
            Assert.AreEqual(true, result["isError"], tool + " should have failed but answered: " + Text(result));
            return Text(result);
        }

        void WithoutReview(string tool, string arguments)
        {
            reviewing = false;
            Ok(tool, arguments);
            reviewing = true;
        }

        static GameObject Get(string name)
        {
            return Targets.AllObjects(true).SingleOrDefault(g => g.name == name);
        }

        static void AssertAt(Vector3 expected, string name)
        {
            Assert.AreEqual(expected.x, Get(name).transform.position.x, 0.001f);
            Assert.AreEqual(expected.y, Get(name).transform.position.y, 0.001f);
            Assert.AreEqual(expected.z, Get(name).transform.position.z, 0.001f);
        }

        [Test]
        public void NothingWaitsWhenReviewIsOff()
        {
            reviewing = false;
            var answer = Ok("create_gameobject", "{\"name\":\"Free\"}");
            StringAssert.DoesNotContain("Pending review", answer);
            Assert.IsFalse(McpReview.Pending);
        }

        [Test]
        public void ARejectedCreationDisappears()
        {
            var answer = Ok("create_gameobject", "{\"name\":\"Ghosted\",\"primitive\":\"Cube\"}");
            StringAssert.Contains("Pending review", answer);
            Assert.AreEqual(ReviewKind.Created, McpReview.Changes.Single().Kind);
            Assert.IsTrue(McpReview.Reject());
            Assert.IsNull(Get("Ghosted"));
            Assert.IsFalse(McpReview.Pending);
            Assert.AreEqual("rejected", McpReview.LastDecision);
        }

        [Test]
        public void ARejectedMoveComesBackAndAnAcceptedOneStays()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Mover\",\"primitive\":\"Cube\"}");
            Ok("set_transform", "{\"target\":\"Mover\",\"position\":[5,0,0]}");
            Ok("set_transform", "{\"target\":\"Mover\",\"position\":[7,0,0]}");
            var change = McpReview.Changes.Single();
            Assert.AreEqual(ReviewKind.Changed, change.Kind);
            Assert.AreEqual(1, change.Shape.Count);
            Assert.IsTrue(McpReview.Reject());
            AssertAt(Vector3.zero, "Mover");

            Ok("set_transform", "{\"target\":\"Mover\",\"position\":[3,0,0]}");
            McpReview.Accept();
            AssertAt(new Vector3(3, 0, 0), "Mover");
            Assert.IsFalse(McpReview.Pending);
            Assert.AreEqual("accepted", McpReview.LastDecision);
        }

        [Test]
        public void ARejectedDeletionBringsTheObjectBack()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Victim\",\"primitive\":\"Cube\"}");
            Ok("delete_gameobject", "{\"target\":\"Victim\"}");
            var change = McpReview.Changes.Single();
            Assert.AreEqual(ReviewKind.Deleted, change.Kind);
            Assert.AreEqual(1, change.Shape.Count);
            Assert.Greater(change.Before.size.x, 0f);
            Assert.IsTrue(McpReview.Reject());
            Assert.IsNotNull(Get("Victim"));
        }

        [Test]
        public void SomethingMadeThenRemovedLeavesNothingToReview()
        {
            Ok("create_gameobject", "{\"name\":\"Passing\"}");
            var answer = Ok("delete_gameobject", "{\"target\":\"Passing\"}");
            StringAssert.DoesNotContain("Pending review", answer);
            Assert.IsFalse(McpReview.Pending);
        }

        [Test]
        public void MovingThenDeletingStillRestoresTheOriginalPlace()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Box\"}");
            Ok("set_transform", "{\"target\":\"Box\",\"position\":[4,0,0]}");
            Ok("delete_gameobject", "{\"target\":\"Box\"}");
            Assert.AreEqual(ReviewKind.Deleted, McpReview.Changes.Single().Kind);
            Assert.IsTrue(McpReview.Reject());
            AssertAt(Vector3.zero, "Box");
        }

        [Test]
        public void AnOlderObjectLostInsideANewParentCanStillComeBack()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Veteran\"}");
            Ok("create_gameobject", "{\"name\":\"Group\"}");
            Ok("set_parent", "{\"target\":\"Veteran\",\"parent\":\"Group\"}");
            Ok("delete_gameobject", "{\"target\":\"Group\"}");
            var change = McpReview.Changes.Single();
            Assert.AreEqual(ReviewKind.Deleted, change.Kind);
            Assert.AreEqual("Veteran", change.Name);
            Assert.IsTrue(McpReview.Reject());
            Assert.IsNotNull(Get("Veteran"));
            Assert.IsNull(Get("Veteran").transform.parent);
            Assert.IsNull(Get("Group"));
        }

        [TestCase("write_text_asset")]
        [TestCase("create_material")]
        [TestCase("execute_csharp")]
        [TestCase("execute_menu_item")]
        [TestCase("save_scene")]
        [TestCase("open_scene")]
        [TestCase("play_mode")]
        [TestCase("undo")]
        public void ToolsThatCannotBeUndoneAreRefusedWhileReviewing(string tool)
        {
            StringAssert.Contains("Review mode", Refused(tool, "{}"));
        }

        [Test]
        public void AssetsStayUntouchedWhileReviewing()
        {
            const string material = Folder + "/paint.mat";
            WithoutReview("create_material", "{\"path\":\"" + material + "\"}");
            var before = File.ReadAllText(material);
            var answer = Refused("set_properties", "{\"target\":\"" + material + "\",\"properties\":{\"m_CustomRenderQueue\":2500}}");
            StringAssert.Contains("Review mode", answer);
            Assert.AreEqual(before, File.ReadAllText(material));
        }

        [Test]
        public void AFailedCallKeepsTheEarlierReview()
        {
            Ok("create_gameobject", "{\"name\":\"Solid\"}");
            Refused("update_gameobject", "{\"target\":\"Solid\",\"tag\":\"NoSuchTag\"}");
            Refused("create_gameobject", "{\"name\":\"Half\",\"components\":[\"NoSuchComponent\"]}");
            Assert.AreEqual("Solid", McpReview.Changes.Single().Name);
            Assert.IsTrue(McpReview.Reject());
            Assert.IsNull(Get("Solid"));
        }

        [Test]
        public void TheEditorStateReportsTheReview()
        {
            Ok("create_gameobject", "{\"name\":\"Reported\"}");
            StringAssert.Contains("\"pending\":1", Ok("get_editor_state", "{}"));
            McpReview.Accept();
            StringAssert.Contains("\"last_decision\":\"accepted\"", Ok("get_editor_state", "{}"));
        }

        [Test]
        public void EverythingAboutAChangeIsStoredWhereAScriptReloadKeepsIt()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Slider\",\"primitive\":\"Cube\"}");
            WithoutReview("create_gameobject", "{\"name\":\"Doomed\",\"primitive\":\"Sphere\",\"position\":[0,0,3]}");
            Ok("set_transform", "{\"target\":\"Slider\",\"position\":[2,0,0]}");
            Ok("delete_gameobject", "{\"target\":\"Doomed\"}");
            Ok("create_gameobject", "{\"name\":\"Kept\"}");

            var state = new SerializedObject(Resources.FindObjectsOfTypeAll<ScriptableObject>().Single(o => o.GetType().Name == "ReviewState"));
            var changes = state.FindProperty("Changes");
            var moved = changes.GetArrayElementAtIndex(0);
            var deleted = changes.GetArrayElementAtIndex(1);
            Assert.AreEqual(1, state.FindProperty("Made").arraySize);
            Assert.IsNotNull(moved.FindPropertyRelative("Target").objectReferenceValue);
            Assert.IsNotNull(moved.FindPropertyRelative("Shape").GetArrayElementAtIndex(0).FindPropertyRelative("Mesh").objectReferenceValue);
            Assert.AreEqual(0f, moved.FindPropertyRelative("Placement").FindPropertyRelative("e03").floatValue, 0.001f);
            Assert.IsNotEmpty(moved.FindPropertyRelative("Original").stringValue);
            Assert.AreEqual(1, deleted.FindPropertyRelative("Shape").arraySize);
            Assert.AreEqual(3f, deleted.FindPropertyRelative("Before").boundsValue.center.z, 0.001f);
        }

        [Test]
        public void AnAcceptedChangeUndoneLaterDoesNotComeBackForReview()
        {
            Ok("create_gameobject", "{\"name\":\"Taken\"}");
            McpReview.Accept();
            Undo.PerformUndo();
            Assert.IsNull(Get("Taken"));
            Assert.IsFalse(McpReview.Pending);
        }

        [Test]
        public void UndoingByHandClearsTheList()
        {
            Ok("create_gameobject", "{\"name\":\"Undone\"}");
            Undo.PerformUndo();
            Assert.IsNull(Get("Undone"));
            Assert.IsFalse(McpReview.Pending);
        }

        [Test]
        public void AToolOfYoursThatReportsNothingIsListedByItsName()
        {
            UseOnlyTheFlagTool();
            StringAssert.Contains("Pending review", Ok("plant_flag", "{}"));
            Assert.AreEqual("plant_flag", McpReview.Changes.Single().Name);
            Assert.IsTrue(McpReview.Reject());
            Assert.IsNull(Get("Flag"));
        }

        [Test]
        public void AnOlderObjectDeletedInsideANewGroupIsListed()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Trees\"}");
            WithoutReview("create_gameobject", "{\"name\":\"Oak\",\"parent\":\"Trees\"}");
            Ok("create_gameobject", "{\"name\":\"Environment\"}");
            Ok("set_parent", "{\"target\":\"Trees\",\"parent\":\"Environment\"}");
            Ok("delete_gameobject", "{\"target\":\"Environment/Trees/Oak\"}");
            Assert.IsTrue(McpReview.Changes.Any(c => c.Kind == ReviewKind.Deleted && c.Name == "Oak"));
        }

        [Test]
        public void AnObjectYouPutInANewGroupIsListedWhenTheGroupGoes()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Mine\"}");
            Ok("create_gameobject", "{\"name\":\"Group\"}");
            Undo.IncrementCurrentGroup();
            Undo.SetTransformParent(Get("Mine").transform, Get("Group").transform, "drag");
            Ok("delete_gameobject", "{\"target\":\"Group\"}");
            Assert.AreEqual("Mine", McpReview.Changes.Single().Name);
            Assert.IsTrue(McpReview.Reject());
            Assert.IsNull(Get("Mine").transform.parent);
        }

        [Test]
        public void ACopyTakenOutOfADeletedDuplicateStillWaits()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Turret\"}");
            WithoutReview("create_gameobject", "{\"name\":\"Gun\",\"parent\":\"Turret\"}");
            Ok("duplicate_gameobject", "{\"target\":\"Turret\",\"name\":\"Turret2\"}");
            Ok("set_parent", "{\"target\":\"Turret2/Gun\"}");
            Ok("delete_gameobject", "{\"target\":\"Turret2\"}");
            Assert.AreEqual(ReviewKind.Created, McpReview.Changes.Single().Kind);
            Assert.IsTrue(McpReview.Reject());
            Assert.AreEqual(1, Targets.AllObjects(true).Count(g => g.name == "Gun"));
        }

        [Test]
        public void ARemovedNewObjectNeverPassesForAnotherOfTheSameName()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Rig\"}");
            WithoutReview("create_gameobject", "{\"name\":\"Light\",\"parent\":\"Rig\"}");
            Ok("create_gameobject", "{\"name\":\"Light\"}");
            Undo.PerformUndo();
            Assert.IsFalse(McpReview.Pending);
        }

        [Test]
        public void UndoThenRedoKeepsTheChangeInTheList()
        {
            Ok("create_gameobject", "{\"name\":\"Again\"}");
            Undo.PerformUndo();
            Undo.PerformRedo();
            Assert.AreEqual("Again", McpReview.Changes.Single().Name);
        }

        [Test]
        public void UndoingADeletionBringsBackWhatItHadSwallowed()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Rig\"}");
            Ok("create_gameobject", "{\"name\":\"Marker\",\"parent\":\"Rig\"}");
            Ok("delete_gameobject", "{\"target\":\"Rig\"}");
            Undo.PerformUndo();
            var change = McpReview.Changes.Single();
            Assert.AreEqual(ReviewKind.Created, change.Kind);
            Assert.AreEqual("Marker", change.Name);
        }

        [Test]
        public void AMoveUndoneByHandNoLongerWaits()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Mover\"}");
            Ok("set_transform", "{\"target\":\"Mover\",\"position\":[5,0,0]}");
            Undo.PerformUndo();
            Assert.IsFalse(McpReview.Pending);
            Undo.PerformRedo();
            Assert.AreEqual(ReviewKind.Changed, McpReview.Changes.Single().Kind);
        }

        [Test]
        public void AChangePutBackByHandNoLongerWaits()
        {
            WithoutReview("create_gameobject", "{\"name\":\"Lamp\"}");
            Ok("add_component", "{\"target\":\"Lamp\",\"type\":\"Light\"}");
            Ok("update_gameobject", "{\"target\":\"Lamp\",\"active\":false}");
            Assert.AreEqual(1, McpReview.Changes.Count);
            Object.DestroyImmediate(Get("Lamp").GetComponent<Light>());
            Get("Lamp").SetActive(true);
            McpReview.Refresh();
            Assert.IsFalse(McpReview.Pending);
        }

        [Test]
        public void ClosingAnotherSceneKeepsTheReview()
        {
            AssetDatabase.CreateFolder("Assets", "RavenLinkTests");
            var main = SceneManager.GetActiveScene();
            Assert.IsTrue(EditorSceneManager.SaveScene(main, Folder + "/Main.unity"));
            var extra = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(main);
            UseOnlyTheFlagTool();
            Ok("plant_flag", "{}");
            EditorSceneManager.CloseScene(extra, true);
            Assert.IsTrue(McpReview.Pending);
            Assert.IsTrue(McpReview.Reject());
            Assert.IsNull(Get("Flag"));
        }

        [Test]
        public void ReviewTurnedOnWhileACallWaitsStillApplies()
        {
            reviewing = false;
            dispatcher = new McpDispatcher(ToolRegistry.Discover(), new LateMainThread(() => reviewing = true));
            dispatcher.Access = () => AccessLevel.Full;
            dispatcher.Reviewing = () => reviewing;
            StringAssert.Contains("Review mode", Refused("create_material", "{\"path\":\"" + Folder + "/late.mat\"}"));
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<Material>(Folder + "/late.mat"));
        }

        [Test]
        public void APrefabAssetCannotBeEditedByIdWhileReviewing()
        {
            AssetDatabase.CreateFolder("Assets", "RavenLinkTests");
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var asset = PrefabUtility.SaveAsPrefabAsset(cube, Folder + "/block.prefab");
            Object.DestroyImmediate(cube);
            var id = GlobalObjectId.GetGlobalObjectIdSlow(asset).ToString();
            StringAssert.Contains("Review mode", Refused("set_transform", "{\"target\":\"" + id + "\",\"position\":[9,0,0]}"));
            Assert.AreEqual(Vector3.zero, AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/block.prefab").transform.position);
        }

        void UseOnlyTheFlagTool()
        {
            var registry = new ToolRegistry();
            registry.Add(new ToolDefinition
            {
                Name = "plant_flag",
                Description = "p",
                Undoable = true,
                Handler = a =>
                {
                    Undo.RegisterCreatedObjectUndo(new GameObject("Flag"), "flag");
                    return "planted";
                }
            });
            dispatcher = new McpDispatcher(registry, new ImmediateMainThread());
            dispatcher.Reviewing = () => true;
        }

        sealed class LateMainThread : IMainThread
        {
            readonly System.Action before;

            public LateMainThread(System.Action before)
            {
                this.before = before;
            }

            public object Invoke(System.Func<object> work)
            {
                before();
                return work();
            }
        }

        [Test]
        public void TheGhostShaderCompiles()
        {
            var shader = Shader.Find("Hidden/RavenLink/Hologram");
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
        }
    }
}
