using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace RavenLink.Tests
{
    public class ReliabilityTests
    {
        const string Folder = "Assets/RavenLinkTests";

        McpDispatcher dispatcher;
        int nextId;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            dispatcher = new McpDispatcher(ToolRegistry.Discover(), new ImmediateMainThread());
            dispatcher.Access = () => AccessLevel.Full;
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(Folder);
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

        Dictionary<string, object> Ok(string tool, string arguments)
        {
            var result = Run(tool, arguments);
            Assert.AreEqual(false, result["isError"], Text(result));
            return result;
        }

        string Refused(string tool, string arguments)
        {
            var result = Run(tool, arguments);
            Assert.AreEqual(true, result["isError"], tool + " should have failed but answered: " + Text(result));
            return Text(result);
        }

        static int Count(string name)
        {
            return Targets.AllObjects(true).Count(g => g.name == name);
        }

        [Test]
        public void AHierarchyCutShortStillAnswers()
        {
            Ok("create_gameobject", "{\"name\":\"First\"}");
            Ok("create_gameobject", "{\"name\":\"Second\"}");
            StringAssert.Contains("\"truncated\":true", Text(Ok("get_hierarchy", "{\"max_nodes\":1}")));
        }

        [Test]
        public void AMisspelledArgumentIsRefusedInsteadOfIgnored()
        {
            var message = Refused("create_gameobject", "{\"name\":\"Typo\",\"postion\":[1,2,3]}");
            StringAssert.Contains("postion", message);
            StringAssert.Contains("position", message);
            Assert.AreEqual(0, Count("Typo"));
        }

        [Test]
        public void AFailedCallLeavesNothingBehind()
        {
            Ok("create_gameobject", "{\"name\":\"Keep\"}");
            Refused("update_gameobject", "{\"target\":\"Keep\",\"name\":\"Renamed\",\"tag\":\"NoSuchTag\"}");
            Assert.AreEqual(1, Count("Keep"));
            Assert.AreEqual(0, Count("Renamed"));

            Refused("create_gameobject", "{\"name\":\"Half\",\"primitive\":\"Cube\",\"components\":[\"NoSuchComponent\"]}");
            Assert.AreEqual(0, Count("Half"));
            Assert.AreEqual(1, Count("Keep"));

            Refused("delete_gameobject", "{\"target\":\"NoSuchObject\"}");
            Assert.AreEqual(1, Count("Keep"));
        }

        [Test]
        public void CompilerErrorsReachTheConsole()
        {
            ConsoleBuffer.Attach();
            ConsoleBuffer.Clear();
            var error = new UnityEditor.Compilation.CompilerMessage { message = "Assets/Broken.cs(1,42): error CS0029: nope", type = UnityEditor.Compilation.CompilerMessageType.Error };
            CompileWatch.Record("Library/ScriptAssemblies/Assembly-CSharp.dll", new[] { error });
            StringAssert.Contains("CS0029", Text(Ok("get_console_logs", "{\"level\":\"error\"}")));
        }

        [Test]
        public void ExistingFilesAreNotReplacedUnlessAskedTo()
        {
            const string note = Folder + "/note.txt";
            Ok("write_text_asset", "{\"path\":\"" + note + "\",\"content\":\"first\"}");
            var message = Refused("write_text_asset", "{\"path\":\"" + note + "\",\"content\":\"second\"}");
            StringAssert.Contains("overwrite", message);
            Assert.AreEqual("first", File.ReadAllText(note));
            Ok("write_text_asset", "{\"path\":\"" + note + "\",\"content\":\"second\",\"overwrite\":true}");
            Assert.AreEqual("second", File.ReadAllText(note));

            const string material = Folder + "/paint.mat";
            Ok("create_material", "{\"path\":\"" + material + "\"}");
            StringAssert.Contains("overwrite", Refused("create_material", "{\"path\":\"" + material + "\"}"));

            const string prefab = Folder + "/crate.prefab";
            Ok("create_gameobject", "{\"name\":\"Crate\"}");
            Ok("create_prefab", "{\"target\":\"Crate\",\"path\":\"" + prefab + "\"}");
            StringAssert.Contains("overwrite", Refused("create_prefab", "{\"target\":\"Crate\",\"path\":\"" + prefab + "\"}"));
        }

        [Test]
        public void ObjectsThatShareANameAreNeverPickedAtRandom()
        {
            Ok("create_gameobject", "{\"name\":\"Twin\"}");
            Ok("create_gameobject", "{\"name\":\"Twin\"}");
            var message = Refused("delete_gameobject", "{\"target\":\"Twin\"}");
            StringAssert.Contains("Twin[0]", message);
            StringAssert.Contains("Twin[1]", message);
            Assert.AreEqual(2, Count("Twin"));

            Ok("delete_gameobject", "{\"target\":\"Twin[1]\"}");
            Assert.AreEqual(1, Count("Twin"));
            Ok("delete_gameobject", "{\"target\":\"Twin\"}");
            Assert.AreEqual(0, Count("Twin"));
        }

        [Test]
        public void NewObjectsInAnUnsavedSceneHaveIdsThatWork()
        {
            var first = (Dictionary<string, object>)Json.Parse(Text(Ok("create_gameobject", "{\"name\":\"One\"}")));
            var second = (Dictionary<string, object>)Json.Parse(Text(Ok("create_gameobject", "{\"name\":\"Two\"}")));
            Assert.AreNotEqual(first["id"], second["id"]);
            Ok("delete_gameobject", "{\"target\":\"" + second["id"] + "\"}");
            Assert.AreEqual(1, Count("One"));
            Assert.AreEqual(0, Count("Two"));
        }

        [Test]
        public void ChangesToAPrefabAssetReachTheFile()
        {
            const string prefab = Folder + "/body.prefab";
            Ok("create_gameobject", "{\"name\":\"Body\",\"components\":[\"Rigidbody\"]}");
            Ok("create_prefab", "{\"target\":\"Body\",\"path\":\"" + prefab + "\"}");
            Ok("set_properties", "{\"target\":\"" + prefab + "\",\"component\":\"Rigidbody\",\"properties\":{\"m_Mass\":7.5}}");
            StringAssert.Contains("m_Mass: 7.5", File.ReadAllText(prefab));
        }

        [Test]
        public void RemovingAComponentThatIsStillNeededIsAFailure()
        {
            Ok("create_gameobject", "{\"name\":\"Joint\",\"components\":[\"Rigidbody\",\"FixedJoint\"]}");
            LogAssert.ignoreFailingMessages = true;
            try
            {
                Refused("remove_component", "{\"target\":\"Joint\",\"type\":\"Rigidbody\"}");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
            Assert.IsNotNull(GameObject.Find("Joint").GetComponent<Rigidbody>());
        }

        [Test]
        public void ValuesThatMakeNoSenseAreRefused()
        {
            Ok("create_gameobject", "{\"name\":\"Strict\",\"primitive\":\"Cube\"}");
            Refused("update_gameobject", "{\"target\":\"Strict\",\"active\":\"yes\"}");
            Assert.IsNotNull(GameObject.Find("Strict"));
            Refused("set_transform", "{\"target\":\"Strict\",\"position\":{\"x\":1,\"Y\":2}}");
            Assert.AreEqual(Vector3.zero, GameObject.Find("Strict").transform.position);
            Refused("set_properties", "{\"target\":\"Strict\",\"component\":\"BoxCollider\",\"properties\":{\"m_Size\":{\"X\":2}}}");
            Assert.AreEqual(Vector3.one, GameObject.Find("Strict").GetComponent<BoxCollider>().size);
        }

        [Test]
        public void ASpriteFieldAcceptsTheTextureThatHoldsTheSprite()
        {
            const string image = Folder + "/dot.png";
            Directory.CreateDirectory(Folder);
            var texture = new Texture2D(4, 4);
            File.WriteAllBytes(image, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(image);
            var importer = (TextureImporter)AssetImporter.GetAtPath(image);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();

            Ok("create_gameobject", "{\"name\":\"Picture\",\"components\":[\"SpriteRenderer\"]}");
            Ok("set_properties", "{\"target\":\"Picture\",\"component\":\"SpriteRenderer\",\"properties\":{\"m_Sprite\":\"" + image + "\"}}");
            Assert.IsNotNull(GameObject.Find("Picture").GetComponent<SpriteRenderer>().sprite);
        }

        [Test]
        public void AReferenceThatDoesNotFitTheFieldIsAFailure()
        {
            const string material = Folder + "/wrong.mat";
            Ok("create_material", "{\"path\":\"" + material + "\"}");
            Ok("create_gameobject", "{\"name\":\"Linked\",\"components\":[\"Rigidbody\",\"FixedJoint\"]}");
            Refused("set_properties", "{\"target\":\"Linked\",\"component\":\"FixedJoint\",\"properties\":{\"m_ConnectedBody\":\"" + material + "\"}}");
        }

        [Test]
        public void ExecuteCSharpKeepsItsLogsWhenTheBufferIsFull()
        {
            ConsoleBuffer.Attach();
            for (var i = 0; i < 510; i++) Debug.Log("filler " + i);
            var result = Ok("execute_csharp", "{\"code\":\"Debug.Log(\\\"after-the-flood\\\"); return Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length >= 0;\"}");
            StringAssert.Contains("after-the-flood", Text(result));
        }
    }
}
