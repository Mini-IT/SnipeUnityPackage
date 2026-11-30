using System;
using System.Collections;
using System.Collections.Generic;
using MiniIT.Snipe.Api;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.TestTools;

namespace MiniIT.Snipe.Tests.Editor
{
	public class TestUserAttributeCollectionChanges
	{
		private static IEnumerator WaitForRequest(RecordingApi api, int count)
		{
			double deadline = EditorApplication.timeSinceStartup + 5;
			while (api.RequestCount < count && EditorApplication.timeSinceStartup < deadline)
			{
				yield return null;
			}
			Assert.AreEqual(count, api.RequestCount);
		}

		[UnityTest]
		public IEnumerator SetValue_WithSameList_SendsOneFrozenRequest()
		{
			var api = new RecordingApi();
			using var attr = new SnipeApiUserAttribute<List<int>>(api, "items");
			((SnipeApiUserAttribute)attr).SetValueWithoutEvent(new List<object> { 1L, 2L });
			var value = attr.GetValue();
			int changes = 0;
			attr.ValueChanged += (_, current) =>
			{
				changes++;
				Assert.AreSame(value, current);
			};

			value[1] = 3;
			attr.SetValue(value);
			attr.SetValue(value);
			attr.SetValue(new List<int> { 1, 3 });
			attr.GetValue()[1] = 4;

			yield return WaitForRequest(api, 1);
			Assert.AreEqual("attr.set", api.Message);
			Assert.AreEqual("items", api.Data["key"]);
			CollectionAssert.AreEqual(new[] { 1, 3 }, (List<int>)api.Data["val"]);
			Assert.AreEqual(1, changes);
			Assert.IsNull(SnipeApiUserAttributeSyncronizer.Instance.Cancellation);
		}

		[UnityTest]
		public IEnumerator SetValue_WithArrayAndNestedList_SendsFrozenBatch()
		{
			var api = new RecordingApi();
			using var array = new SnipeApiUserAttribute<int[]>(api, "array");
			using var nested = new SnipeApiUserAttribute<List<object>>(api, "nested");
			((SnipeApiUserAttribute)array).SetValueWithoutEvent(new List<object> { (byte)1, 2L });
			var inner = new List<int> { 3 };
			((SnipeApiUserAttribute)nested).SetValueWithoutEvent(new List<object> { inner });

			int[] value = array.GetValue();
			value[0] = 5;
			array.SetValue(value);
			inner[0] = 6;
			nested.SetValue(nested.GetValue());
			value[0] = 7;
			inner[0] = 8;

			yield return WaitForRequest(api, 1);
			Assert.AreEqual("attr.setMulti", api.Message);
			var batch = (List<IDictionary<string, object>>)api.Data["data"];
			Assert.AreEqual(2, batch.Count);
			foreach (var entry in batch)
			{
				if (Equals(entry["key"], "array"))
				{
					CollectionAssert.AreEqual(new[] { 5, 2 }, (int[])entry["val"]);
				}
				else
				{
					Assert.AreEqual("nested", entry["key"]);
					var list = (IList)entry["val"];
					CollectionAssert.AreEqual(new[] { 6 }, (IEnumerable)list[0]);
				}
			}
		}

		private sealed class RecordingApi : AbstractSnipeApiService
		{
			public int RequestCount { get; private set; }
			public string Message { get; private set; }
			public IDictionary<string, object> Data { get; private set; }

			public RecordingApi() : base(null, null)
			{
			}

			public override AbstractCommunicatorRequest CreateRequest(string messageType, IDictionary<string, object> data = null)
			{
				Message = messageType;
				Data = data;
				RequestCount++;
				return null;
			}
		}
	}
}
