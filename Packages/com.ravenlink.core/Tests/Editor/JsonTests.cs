using System.Collections.Generic;
using NUnit.Framework;

namespace RavenLink.Tests
{
    public class JsonTests
    {
        [Test]
        public void ParsesObjectsArraysAndScalars()
        {
            var root = (Dictionary<string, object>)Json.Parse("{\"a\":1,\"b\":[true,false,null],\"c\":{\"d\":\"x\"},\"e\":-2.5e1}");
            Assert.AreEqual(1d, root["a"]);
            var list = (List<object>)root["b"];
            Assert.AreEqual(true, list[0]);
            Assert.AreEqual(false, list[1]);
            Assert.IsNull(list[2]);
            Assert.AreEqual("x", ((Dictionary<string, object>)root["c"])["d"]);
            Assert.AreEqual(-25d, root["e"]);
        }

        [Test]
        public void ParsesEscapesAndUnicode()
        {
            Assert.AreEqual("a\"b\\c\n\t\u00e9", Json.Parse("\"a\\\"b\\\\c\\n\\t\\u00e9\""));
        }

        [Test]
        public void RoundTripsNestedData()
        {
            var source = "{\"list\":[1,2,{\"k\":\"v\"}],\"name\":\"line1\\nline2\",\"ok\":true,\"none\":null}";
            Assert.AreEqual(source, Json.Serialize(Json.Parse(source)));
        }

        [Test]
        public void SerializesFloatsWithoutNoise()
        {
            Assert.AreEqual("[0.1,2,1.5]", Json.Serialize(new[] { 0.1f, 2f, 1.5f }));
        }

        [Test]
        public void SerializesNonFiniteNumbersAsNull()
        {
            Assert.AreEqual("[null,null]", Json.Serialize(new[] { double.NaN, double.PositiveInfinity }));
        }

        [Test]
        public void SerializesIntegersAndEnums()
        {
            Assert.AreEqual("[7,9000000000,\"Monday\"]", Json.Serialize(new object[] { 7, 9000000000L, System.DayOfWeek.Monday }));
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("[1,]")]
        [TestCase("{\"a\" 1}")]
        [TestCase("\"open")]
        [TestCase("tru")]
        [TestCase("{} extra")]
        public void RejectsMalformedDocuments(string text)
        {
            Assert.Throws<JsonException>(() => Json.Parse(text));
        }

        [Test]
        public void RejectsDeepNesting()
        {
            Assert.Throws<JsonException>(() => Json.Parse(new string('[', 200) + new string(']', 200)));
        }

        static object Nest(int levels)
        {
            object value = new List<object> { 1 };
            for (var i = 1; i < levels; i++) value = new List<object> { value };
            return value;
        }

        [Test]
        public void SerializesVeryDeepStructuresWithoutOverflowing()
        {
            var text = Json.Serialize(Nest(5000));
            StringAssert.StartsWith("[[[", text);
            StringAssert.Contains("null", text);
        }

        [Test]
        public void AcceptsTheMaximumParseDepthAndRejectsOneMore()
        {
            Assert.DoesNotThrow(() => Json.Parse(new string('[', 64) + new string(']', 64)));
            Assert.Throws<JsonException>(() => Json.Parse(new string('[', 65) + new string(']', 65)));
        }

        [Test]
        public void ParsesAndWritesLargeFlatArrays()
        {
            var sb = new System.Text.StringBuilder("[");
            for (var i = 0; i < 20000; i++) sb.Append(i == 0 ? "" : ",").Append(i);
            sb.Append(']');
            var list = (List<object>)Json.Parse(sb.ToString());
            Assert.AreEqual(20000, list.Count);
            Assert.AreEqual(19999d, list[19999]);
            Assert.AreEqual(sb.ToString(), Json.Serialize(list));
        }

        [Test]
        public void KeepsObjectKeyOrderInsideNestedContainers()
        {
            var source = "{\"b\":{\"c\":[1,{\"d\":null}]},\"a\":2,\"z\":[[],{}]}";
            Assert.AreEqual(source, Json.Serialize(Json.Parse(source)));
        }

        [Test]
        public void LastDuplicateKeyWins()
        {
            var map = (Dictionary<string, object>)Json.Parse("{\"a\":1,\"a\":2}");
            Assert.AreEqual(2d, map["a"]);
        }
    }
}
