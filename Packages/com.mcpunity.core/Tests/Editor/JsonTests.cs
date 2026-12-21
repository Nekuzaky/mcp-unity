using System.Collections.Generic;
using NUnit.Framework;

namespace McpUnity.Tests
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
    }
}
