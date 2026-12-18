using System.Collections.Generic;

namespace MiniIT.Snipe.Api
{
	internal class LogicGraphParser
	{
		private readonly ISnipeTable<SnipeTableGraphsItem> _table;

		public LogicGraphParser(ISnipeTable<SnipeTableGraphsItem> table)
		{
			_table = table;
		}

		public bool TryParse(IDictionary<string, object> data, bool shortState, out LogicGraph graph)
		{
			int id = data.SafeGetValue<int>("id");

			if (!_table.TryGetValue(id, out var tableItem))
			{
				graph = default;
				return false;
			}

			LogicGraphState graphState;
			if (shortState)
			{
				if (!data.TryGetValue("nodeID", out int nodeID))
				{
					graph = default;
					return false;
				}
				graphState = new LogicGraphState(nodeID, null, null);
			}
			else
			{
				data.TryGetValue("state", out IDictionary<string, object> stateData);
				graphState = ParseGraphState(stateData);
			}

			graph = new LogicGraph(id, tableItem, graphState);
			return true;
		}

		private static LogicGraphState ParseGraphState(IDictionary<string, object> data)
		{
			if (data == null)
			{
				return default;
			}

			if (!data.TryGetValue("nodeID", out int nodeID))
			{
				nodeID = data.SafeGetValue<int>("id");
			}
			string errorCode = data.SafeGetString("errorCode");
			IDictionary<string, object> nodeVars = null;

			if (data.TryGetValue("vars", out object value) && value is IDictionary<string, object> dataVars)
			{
				nodeVars = dataVars;
			}

			return new LogicGraphState(nodeID, errorCode, nodeVars);
		}
	}
}
