using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RavenLink.Tests
{
    public class BatchTests
    {
        const string Folder = "Assets/RavenLinkBatchTests";

        McpDispatcher dispatcher;
        List<ToolCall> calls;
        List<ToolCall> steps;
        AccessLevel access;
        bool reviewing;
        bool activity;
        int nextId;

        [SetUp]
        public void SetUp()
        {
            McpReview.Accept();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            calls = new List<ToolCall>();
            steps = new List<ToolCall>();
            access = AccessLevel.Standard;
            reviewing = false;
            activity = AiActivity.Enabled;
            AiActivity.Enabled = true;
            dispatcher = Dispatcher(ToolRegistry.Discover());
        }

        [TearDown]
        public void TearDown()
        {
            McpReview.Accept();
            BatchRun.BudgetMilliseconds = 45000;
            AiActivity.Enabled = activity;
            AssetDatabase.DeleteAsset(Folder);
        }

        McpDispatcher Dispatcher(ToolRegistry registry)
        {
            return new McpDispatcher(registry, new ImmediateMainThread())
            {
                Access = () => access,
                Reviewing = () => reviewing,
                OnToolCall = calls.Add,
                OnStep = steps.Add
            };
        }

        static string Step(string tool, string arguments)
        {
            return "{\"tool\":\"" + tool + "\",\"args\":" + arguments + "}";
        }

        static string Create(string name)
        {
            return Step("create_gameobject", "{\"name\":\"" + name + "\"}");
        }

        Dictionary<string, object> Batch(params string[] requested)
        {
            var id = ++nextId;
            var reply = (Dictionary<string, object>)Json.Parse(dispatcher.Handle(
                "{\"jsonrpc\":\"2.0\",\"id\":" + id + ",\"method\":\"tools/call\",\"params\":{\"name\":\"run_batch\",\"arguments\":{\"steps\":[" + string.Join(",", requested) + "]}}}"));
            return (Dictionary<string, object>)reply["result"];
        }

        static string Text(Dictionary<string, object> result)
        {
            return string.Join("\n", ((List<object>)result["content"]).Cast<Dictionary<string, object>>().Select(i => i.TryGetValue("text", out var text) ? (string)text : string.Empty));
        }

        string Refused(params string[] requested)
        {
            var result = Batch(requested);
            Assert.AreEqual(true, result["isError"], "the batch should have failed but answered: " + Text(result));
            return Text(result);
        }

        static GameObject Get(string name)
        {
            return Targets.AllObjects(true).SingleOrDefault(g => g.name == name);
        }

        [Test]
        public void RunsStepsInOrderAndUndoesThemTogether()
        {
            var result = Batch(
                Create("Root"),
                Step("create_gameobject", "{\"name\":\"Child\",\"parent\":\"Root\"}"),
                Step("set_transform", "{\"target\":\"Root/Child\",\"position\":[1,2,3]}"),
                Step("get_hierarchy", "{}"));

            Assert.AreEqual(false, result["isError"], Text(result));
            var data = (Dictionary<string, object>)Json.Parse(Text(result));
            Assert.AreEqual(4d, data["steps"]);
            Assert.AreEqual(4, ((List<object>)data["results"]).Count);
            Assert.AreEqual("Root", Get("Child").transform.parent.name);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), Get("Child").transform.localPosition);

            Undo.PerformUndo();
            Assert.IsNull(Get("Root"));
            Assert.IsNull(Get("Child"));
        }

        [Test]
        public void ShowsOneCallAndAuditsEveryStep()
        {
            var result = Batch(Create("One"), Create("Two"));

            Assert.AreEqual(false, result["isError"], Text(result));
            Assert.AreEqual(1, calls.Count);
            Assert.AreEqual("run_batch", calls[0].Name);
            Assert.AreEqual("2 steps", calls[0].Target);
            CollectionAssert.AreEqual(new[] { "create_gameobject", "create_gameobject" }, steps.Select(s => s.Name).ToArray());
            Assert.IsTrue(steps.All(s => s.Ok));
            StringAssert.Contains("run_batch 2/2", steps[1].Note);
            StringAssert.Contains("Two", steps[1].Arguments);
            Assert.IsTrue(AiActivity.Marks.Any(m => m.Name == "Two" && m.Tool == "create_gameobject"));
        }

        [Test]
        public void AFailedStepUndoesTheWholeBatch()
        {
            var message = Refused(Create("Gone"), Step("set_transform", "{\"target\":\"Missing\",\"position\":[0,0,0]}"), Create("Never"));

            StringAssert.Contains("Step 2 of 3 (set_transform)", message);
            Assert.IsNull(Get("Gone"));
            Assert.IsNull(Get("Never"));
            Assert.AreEqual(2, steps.Count);
            StringAssert.Contains("undone", steps[0].Note);
            Assert.IsFalse(steps[1].Ok);
            Assert.IsFalse(calls.Single().Ok);
        }

        [Test]
        public void StepsThatCannotBeUndoneStopTheBatchBeforeItStarts()
        {
            var message = Refused(Create("Early"), Step("save_scene", "{}"));

            StringAssert.Contains("Step 2 of 2", message);
            StringAssert.Contains("cannot be undone", message);
            Assert.IsNull(Get("Early"));
            Assert.AreEqual(0, steps.Count);
        }

        [Test]
        public void RefusesAMalformedBatchBeforeItStarts()
        {
            StringAssert.Contains("cannot contain another batch", Refused(Step("run_batch", "{\"steps\":[]}")));
            StringAssert.Contains("unknown tool", Refused(Step("nope", "{}")));
            StringAssert.Contains("no argument called", Refused(Create("Kept"), Step("create_gameobject", "{\"name\":\"x\",\"nmae\":\"y\"}")));
            StringAssert.Contains("no field called", Refused("{\"tool\":\"get_hierarchy\",\"arguments\":{}}"));
            StringAssert.Contains("'steps' is empty", Refused());
            StringAssert.Contains("at most 100", Refused(Enumerable.Repeat(Create("Many"), 101).ToArray()));
            Assert.IsEmpty(Targets.AllObjects(true));
        }

        [Test]
        public void ReadOnlyAccessRefusesABatch()
        {
            access = AccessLevel.ReadOnly;
            StringAssert.Contains("Read-only", Refused(Create("Locked")));
            Assert.IsNull(Get("Locked"));
        }

        [Test]
        public void AStepThatNeedsFullAccessIsRefused()
        {
            var registry = ToolRegistry.Discover();
            registry.Add(new ToolDefinition { Name = "risky", Description = "Test.", Elevated = true, Undoable = true, Handler = a => "ran" });
            dispatcher = Dispatcher(registry);

            StringAssert.Contains("needs Full access", Refused(Step("risky", "{}")));
            access = AccessLevel.Full;
            Assert.AreEqual(false, Batch(Step("risky", "{}"))["isError"]);
        }

        [Test]
        public void ReviewCoversTheWholeBatch()
        {
            reviewing = true;
            var result = Batch(Create("A"), Create("B"));

            StringAssert.Contains("Pending review", Text(result));
            Assert.AreEqual(2, McpReview.PendingCount);
            Assert.IsTrue(McpReview.Reject());
            Assert.IsNull(Get("A"));
            Assert.IsNull(Get("B"));
        }

        [Test]
        public void AProjectToolInAReviewedBatchIsListed()
        {
            var registry = ToolRegistry.Discover();
            registry.Add(new ToolDefinition { Name = "custom_step", Description = "Test.", Undoable = true, Handler = a => "ran" });
            dispatcher = Dispatcher(registry);
            reviewing = true;

            var result = Batch(Step("custom_step", "{}"));

            Assert.AreEqual(false, result["isError"], Text(result));
            Assert.IsTrue(McpReview.Pending);
            Assert.AreEqual("run_batch", McpReview.Changes.Single().Name);
        }

        [Test]
        public void AssetsAreNotEditedInABatch()
        {
            AssetDatabase.CreateFolder("Assets", "RavenLinkBatchTests");
            var path = Folder + "/kept.mat";
            AssetDatabase.CreateAsset(new Material(Shader.Find("Hidden/InternalErrorShader")), path);

            var message = Refused(Step("set_properties", "{\"target\":\"" + path + "\",\"properties\":{\"m_Name\":\"changed\"}}"));

            StringAssert.Contains("is an asset", message);
            Assert.AreEqual("kept", AssetDatabase.LoadAssetAtPath<Material>(path).name);
        }

        [Test]
        public void ABatchThatTakesTooLongIsUndone()
        {
            BatchRun.BudgetMilliseconds = -1;
            StringAssert.Contains("ran out of time", Refused(Create("Slow")));
            Assert.IsNull(Get("Slow"));
        }
    }
}
