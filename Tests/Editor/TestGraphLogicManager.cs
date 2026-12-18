using System;
using System.Collections.Generic;
using MiniIT.Snipe.Api;
using NUnit.Framework;

namespace MiniIT.Snipe.Tests.Editor
{
	public class TestGraphLogicManager
	{
		[Test]
		public void RequestsOneSnapshotPerSessionAndAppliesShortUpdates()
		{
			using var communicator = new TestCommunicator();
			var table = new SnipeTable<SnipeTableGraphsItem> { Loaded = true };
			table._items.Add(1, new SnipeTableGraphsItem());
			table._items.Add(2, new SnipeTableGraphsItem());
			using var manager = new GraphLogicManager(communicator,
				(type, data) => new TestRequest(communicator, type, data),
				table, communicator.Services);

			int snapshots = 0;
			manager.RequestGraphGet(_ => snapshots++);
			Assert.IsEmpty(communicator.SentRequests);

			communicator.LoggedIn = true;
			communicator.RaiseMessageReceived(SnipeMessageTypes.USER_LOGIN, SnipeErrorCodes.OK, null, 1);
			communicator.RaiseMessageReceived(SnipeMessageTypes.USER_LOGIN, SnipeErrorCodes.ALREADY_LOGGED_IN, null, 2);
			Assert.AreEqual(1, communicator.SentRequests.Count);
			Assert.AreEqual("graph.get", communicator.SentRequests[0]);

			var state = new Dictionary<string, object>
			{
				["nodeID"] = 10,
				["vars"] = new Dictionary<string, object> { ["count"] = 3 },
			};
			communicator.RaiseMessageReceived("graph.get", SnipeErrorCodes.OK, new Dictionary<string, object>
			{
				["list"] = new[]
				{
					new Dictionary<string, object> { ["id"] = 1, ["state"] = state },
					new Dictionary<string, object> { ["id"] = 2, ["state"] = state },
				},
			}, 1);
			Assert.AreEqual(1, snapshots);
			Assert.IsTrue(manager.TryGetGraphAndVar(1, "count", out _, out _));

			int updated = 0;
			manager.GraphUpdated += _ => updated++;
			communicator.RaiseMessageReceived("graph.short", "", new Dictionary<string, object>
			{
				["list"] = new[] { new Dictionary<string, object> { ["id"] = 1, ["nodeID"] = 11 } },
			}, 0);
			Assert.AreEqual(1, updated);
			Assert.AreEqual(11, manager.Graphs[1].State.NodeID);
			Assert.IsFalse(manager.TryGetGraphAndVar(1, "count", out _, out _));
			Assert.AreEqual(10, manager.Graphs[2].State.NodeID);
			Assert.IsTrue(manager.TryGetGraphAndVar(2, "count", out _, out _));

			manager.SetGraphVar(1, "count", 2);
			manager.ChangeGraphVar(1, "count", 1);
			Assert.AreEqual("graph.set", communicator.SentRequests[1]);
			Assert.AreEqual("graph.change", communicator.SentRequests[2]);
			communicator.RaiseMessageReceived("graph.set", SnipeErrorCodes.OK, null, 2);
			communicator.RaiseMessageReceived("graph.change", SnipeErrorCodes.OK, null, 3);

			int finishedId = 0;
			manager.GraphFinished += graph => finishedId = graph.ID;
			communicator.RaiseMessageReceived("graph.finished", "", new Dictionary<string, object> { ["id"] = 1 }, 0);
			Assert.AreEqual(1, finishedId);
			manager.RequestGraphGet(_ => snapshots++);
			Assert.AreEqual(2, snapshots);
			Assert.AreEqual(3, communicator.SentRequests.Count);

			communicator.LoggedIn = false;
			communicator.RaiseConnectionDisrupted();
			Assert.IsEmpty(manager.Graphs);
			communicator.LoggedIn = true;
			communicator.RaiseMessageReceived(SnipeMessageTypes.USER_LOGIN, SnipeErrorCodes.OK, null, 4);
			Assert.AreEqual(4, communicator.SentRequests.Count);
			Assert.AreEqual("graph.get", communicator.SentRequests[3]);
		}

		private sealed class TestRequest : AbstractCommunicatorRequest
		{
			public TestRequest(ISnipeCommunicator communicator, string messageType, IDictionary<string, object> data)
				: base(communicator, communicator.Services, messageType, data)
			{
			}
		}

		private sealed class TestCommunicator : ISnipeCommunicator
		{
			public int InstanceId => 0;
			public string ConnectionId => "test";
			public bool AllowRequestsToWaitForLogin { get; set; }
			public int RestoreConnectionAttempts { get; set; }
			public List<AbstractCommunicatorRequest> Requests { get; } = new List<AbstractCommunicatorRequest>();
			public HashSet<SnipeRequestDescriptor> MergeableRequestTypes { get; } = new HashSet<SnipeRequestDescriptor>();
			public bool Connected => LoggedIn;
			public bool LoggedIn { get; set; }
			public bool? RoomJoined => null;
			public bool BatchMode { get; set; }
			public ISnipeServices Services { get; } = new NullSnipeServices();
			public TimeSpan CurrentRequestElapsed => TimeSpan.Zero;
			public List<string> SentRequests { get; } = new List<string>();

			public event Action ConnectionDisrupted;
			public event MessageReceivedHandler MessageReceived;
			public event Action PreDestroy;

			public event Action ConnectionEstablished
			{
				add { }
				remove { }
			}

			public event Action ConnectionClosed
			{
				add { }
				remove { }
			}

			public event Action ReconnectionScheduled
			{
				add { }
				remove { }
			}

			public void Reconfigure(SnipeOptions options) { }
			public void Start() { }
			public void Disconnect() { }
			public void DisposeRoomRequests() { }
			public void SetIntensiveHeartbeat(bool value) { }

			public int SendRequest(string messageType, IDictionary<string, object> data)
			{
				SentRequests.Add(messageType);
				return SentRequests.Count;
			}

			public void RaiseMessageReceived(string messageType, string errorCode, IDictionary<string, object> data, int requestId)
			{
				MessageReceived?.Invoke(messageType, errorCode, data, requestId);
			}

			public void RaiseConnectionDisrupted()
			{
				ConnectionDisrupted?.Invoke();
			}

			public void DisposeRequests()
			{
				while (Requests.Count > 0)
				{
					Requests[Requests.Count - 1].Dispose();
				}
			}

			public void Dispose()
			{
				PreDestroy?.Invoke();
				DisposeRequests();
			}
		}
	}
}
