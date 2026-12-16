using System;
using System.Collections;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MiniIT.Unity;

namespace MiniIT.Snipe.Tables
{
	public class SnipeTableStreamingAssetsLoader
	{
		private readonly BuiltInTablesListService _builtInTablesListService;
		private readonly ILogger _logger;

		public SnipeTableStreamingAssetsLoader(BuiltInTablesListService builtInTablesListService, ILogger logger)
		{
			_builtInTablesListService = builtInTablesListService;
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
		}

		public async UniTask<bool> LoadAsync(Type wrapperType, IDictionary items, string tableName, long version, CancellationToken cancellationToken = default)
		{
			_logger.LogTrace("ReadFromStramingAssets - {tableName}", tableName);

			if (!TryGetFilePath(tableName, version, out string filePath))
			{
				return false;
			}

			byte[] data = await StreamingAssetsReader.ReadBytesAsync(filePath, cancellationToken);

			if (data == null || data.Length == 0)
			{
				_logger.LogTrace("Failed to read file {filePath}", filePath);
				return false;
			}

			bool loaded = false;

			using (var readStream = new MemoryStream(data))
			{
				try
				{
#if UNITY_WEBGL
					SnipeTableGZipReader.Read(wrapperType, items, readStream);
#else
					// TODO: use cancellationToken
					await SnipeTableGZipReader.ReadAsync(wrapperType, items, readStream);
#endif
					loaded = true;
				}
				catch (Exception e)
				{
					_logger.LogTrace("Failed to read file - {tableName} - {e}", tableName, e);
				}
			}

			if (loaded)
			{
				_logger.LogTrace("Table ready (built-in) - {tableName}", tableName);
			}

			return loaded;
		}

		private bool TryGetFilePath(string tableName, long version, out string filePath)
		{
			filePath = null;
			if (_builtInTablesListService.Items != null && _builtInTablesListService.Items.Count > 0)
			{
				if (!_builtInTablesListService.TryGetTableVersion(tableName, out long builtInVersion) ||
					(version > 0 && version != builtInVersion))
				{
					return false;
				}

				version = builtInVersion;
			}
			else if (version <= 0)
			{
				return false;
			}

			// NOTE: There is a bug - only lowercase works
			// (https://issuetracker.unity3d.com/issues/android-loading-assets-from-assetbundles-takes-significantly-more-time-when-the-project-is-built-as-an-aab)
			filePath = $"{version}_{tableName.ToLowerInvariant()}.jsongz";
			return true;
		}
	}
}
