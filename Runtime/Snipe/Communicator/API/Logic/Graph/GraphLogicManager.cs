using System;
using System.Collections;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using MiniIT.Snipe;

using GraphUpdatedDelegate = System.Action<System.Collections.Generic.Dictionary<int, MiniIT.Snipe.Api.LogicGraph>>;

namespace MiniIT.Snipe.Api
{
	public class GraphLogicManager : AbstractSnipeApiModuleManagerWithTable
	{
		public event GraphUpdatedDelegate GraphUpdated;
		public event Action<LogicGraph> GraphFinished;
		public event Action<LogicGraph> GraphAborted;
		public event Action<LogicGraph> GraphRestarted;

		public Dictionary<int, LogicGraph> Graphs { get; } = new Dictionary<int, LogicGraph>();

		private GraphUpdatedDelegate _graphGetCallbacks;
		private bool _graphGetRequested;
		private bool _graphGetCompleted;

		private readonly LogicGraphParser _graphParser;
		private readonly ILogger _logger;

		public GraphLogicManager(ISnipeCommunicator communicator,
			AbstractSnipeApiService.RequestFactoryMethod requestFactory,
			ISnipeTable<SnipeTableGraphsItem> table,
			ISnipeServices services)
			: base(communicator, requestFactory, table)
		{
			if (services == null)
			{
				throw new ArgumentNullException(nameof(services));
			}

			_graphParser = new LogicGraphParser(table);
			_logger = services.LoggerFactory.CreateLogger<GraphLogicManager>();

			communicator.ConnectionDisrupted += ResetSession;
			communicator.ConnectionClosed += ResetSession;
			RequestGraphGet();
		}

		~GraphLogicManager()
		{
			Dispose();
		}

		public override void Dispose()
		{
			if (_snipeCommunicator != null)
			{
				_snipeCommunicator.ConnectionDisrupted -= ResetSession;
				_snipeCommunicator.ConnectionClosed -= ResetSession;
			}
			ResetSession();

			base.Dispose();

			GC.SuppressFinalize(this);
		}

		public void RequestGraphGet(GraphUpdatedDelegate callback = null)
		{
			if (_snipeCommunicator == null)
			{
				return;
			}

			if (_graphGetCompleted)
			{
				callback?.Invoke(Graphs);
				return;
			}

			_graphGetCallbacks += callback;
			if (!_graphGetRequested && _snipeCommunicator.LoggedIn)
			{
				ProcessMessage(SnipeMessageTypes.USER_LOGIN, SnipeErrorCodes.OK, null, RequestInitialGraphGet);
			}
		}

		private void RequestInitialGraphGet(string errorCode, IDictionary<string, object> data)
		{
			if (_graphGetRequested || _snipeCommunicator?.LoggedIn != true)
			{
				return;
			}

			var request = _requestFactory.Invoke("graph.get");
			if (request != null)
			{
				_graphGetRequested = true;
				request.Request();
			}
		}

		private void ResetSession()
		{
			_graphGetRequested = false;
			_graphGetCompleted = false;
			_graphGetCallbacks = null;
			Graphs.Clear();
		}

		public bool TryGetGraphAndVar(int graphID, string varName, out LogicGraph graph, out object graphVar)
		{
			if (!Graphs.TryGetValue(graphID, out graph) || graph.ID <= 0 || graph.State.NodeID <= 0)
			{
				_logger.LogError($"No graph with ID {graphID} is found");
				graphVar = null;
				return false;
			}

			if (graph.State.Vars == null || !graph.State.Vars.TryGetValue(varName, out object boxedValue))
			{
				graphVar = null;
				return false;
			}

			graphVar = boxedValue;
			return true;
		}

		public void SetGraphVar(int graphID, string name, object value)
		{
			var request = _requestFactory.Invoke("graph.set",
				new Dictionary<string, object>()
				{
					["graphID"] = graphID,
					["name"] = name,
					["val"] = value,
				});
			request?.Request();
		}

		public void ChangeGraphVar(int graphID, string name, int delta)
		{
			var request = _requestFactory.Invoke("graph.change",
				new Dictionary<string, object>()
				{
					["graphID"] = graphID,
					["name"] = name,
					["val"] = delta,
				});
			request?.Request();
		}

		protected override void OnSnipeMessageReceived(string messageType, string errorCode, IDictionary<string, object> data, int requestId)
		{
			switch (messageType)
			{
				case SnipeMessageTypes.USER_LOGIN:
					if (errorCode == SnipeErrorCodes.OK || errorCode == SnipeErrorCodes.ALREADY_LOGGED_IN)
					{
						RequestGraphGet();
					}
					break;

				case "graph.get":
					if (_graphGetRequested && !_graphGetCompleted)
					{
						_graphGetCompleted = true;
						var callbacks = _graphGetCallbacks;
						_graphGetCallbacks = null;
						if (errorCode == SnipeErrorCodes.OK)
						{
							UpdateGraphs(data, shortState: false);
						}
						callbacks?.Invoke(Graphs);
					}
					break;

				case "graph.short":
					if (_graphGetRequested && (string.IsNullOrEmpty(errorCode) || errorCode == SnipeErrorCodes.OK))
					{
						UpdateGraphs(data, shortState: true);
					}
					break;

				case "graph.aborted":
					ProcessGraphEnded(errorCode, data, GraphAborted);
					break;

				case "graph.restarted":
					ProcessGraphEnded(errorCode, data, GraphRestarted);
					break;

				case "graph.finished":
					ProcessGraphEnded(errorCode, data, GraphFinished);
					break;
			}
		}

		private void UpdateGraphs(IDictionary<string, object> data, bool shortState)
		{
			if (data == null || !data.TryGetValue("list", out var list) || list is not IList graphsList)
			{
				return;
			}

			if (!shortState)
			{
				Graphs.Clear();
			}

			foreach (var item in graphsList)
			{
				if (item is IDictionary<string, object> graphData && _graphParser.TryParse(graphData, shortState, out var graph))
				{
					Graphs[graph.ID] = graph;
				}
			}

			GraphUpdated?.Invoke(Graphs);
		}

		private void ProcessGraphEnded(string errorCode, IDictionary<string, object> data, Action<LogicGraph> callback)
		{
			if (data == null || (!string.IsNullOrEmpty(errorCode) && errorCode != SnipeErrorCodes.OK))
			{
				return;
			}

			if (Graphs.TryGetValue(data.SafeGetValue("id", 0), out LogicGraph graph))
			{
				callback?.Invoke(graph);
			}
		}
	}
}
