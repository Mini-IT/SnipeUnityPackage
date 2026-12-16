using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MiniIT.Unity;

namespace MiniIT.Snipe.Tables
{
	public struct BuiltInTablesListItem
	{
		public string name;
		public long version;
	}

	public class BuiltInTablesListService
	{
		public IReadOnlyList<BuiltInTablesListItem> Items => _items;
		private List<BuiltInTablesListItem> _items;
		private readonly ILogger _logger;

		public BuiltInTablesListService(ILogger logger)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		public async UniTask InitializeAsync(CancellationToken cancellationToken = default)
		{
			_items = await ReadBuiltInTablesVersions(cancellationToken);
		}

		public bool TryGetTableVersion(string name, out long version)
		{
			if (_items == null)
			{
				version = 0;

				_logger.LogError($"Not initialized. Call {nameof(InitializeAsync)} first");

				return false;
			}

			foreach (var item in _items)
			{
				if (string.Equals(item.name, name, StringComparison.OrdinalIgnoreCase))
				{
					version = item.version;
					return true;
				}
			}

			version = 0;
			return false;
		}

		private async UniTask<List<BuiltInTablesListItem>> ReadBuiltInTablesVersions(CancellationToken cancellationToken)
		{
			var result = new List<BuiltInTablesListItem>();

			string json = await StreamingAssetsReader.ReadTextAsync("snipe_tables.json", cancellationToken);
			if (string.IsNullOrEmpty(json))
			{
				_logger.LogError("ReadBuiltInTablesVersions failed to read snipe_tables.json");
				return result;
			}

			var wrapper = JsonUtility.ParseDictionary(json);
			if (wrapper?["tables"] is IList list)
			{
				foreach (var loadedItem in list)
				{
					if (loadedItem is IDictionary<string, object> item)
					{
						var resultItem = new BuiltInTablesListItem()
						{
							name = item.SafeGetString("name"),
							version = item.SafeGetValue<long>("version"),
						};

						if (resultItem.version != 0 && !string.IsNullOrEmpty(resultItem.name))
						{
							result.Add(resultItem);
						}
					}
				}
			}

			return result;
		}
	}
}
