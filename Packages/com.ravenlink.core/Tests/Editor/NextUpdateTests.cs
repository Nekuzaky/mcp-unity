using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace RavenLink.Tests
{
    public class NextUpdateTests
    {
        [Test]
        public async Task RunsTheActionOnTheMainThreadAtTheNextUpdate()
        {
            var mainThread = Thread.CurrentThread.ManagedThreadId;
            var ran = false;
            var thread = -1;
            NextUpdate.Run(() =>
            {
                ran = true;
                thread = Thread.CurrentThread.ManagedThreadId;
            });
            Assert.IsFalse(ran, "the action must not run synchronously");
            for (var i = 0; i < 300 && !ran; i++) await Task.Delay(10);
            Assert.IsTrue(ran, "the action ran at an editor update");
            Assert.AreEqual(mainThread, thread);
        }

        [Test]
        public async Task RunsTheActionOnlyOnce()
        {
            var count = 0;
            NextUpdate.Run(() => count++);
            for (var i = 0; i < 300 && count == 0; i++) await Task.Delay(10);
            await Task.Delay(100);
            Assert.AreEqual(1, count);
        }

        [Test]
        public async Task ErrorsInTheActionAreRecordedNotSwallowed()
        {
            var before = McpLog.IgnoredCount;
            var message = "deferred failure " + Guid.NewGuid();
            LogAssert.Expect(LogType.Warning, new Regex("deferred failure"));
            NextUpdate.Run(() => throw new InvalidOperationException(message));
            for (var i = 0; i < 300 && McpLog.IgnoredCount == before; i++) await Task.Delay(10);
            Assert.AreEqual(before + 1, McpLog.IgnoredCount);
            StringAssert.Contains(message, McpLog.LastIssue);
        }
    }
}
