namespace SLCASExamplePLMMaskAlarms
{
	using System;
	using System.Collections.Generic;
	using System.Globalization;
	using System.Linq;

	using Skyline.DataMiner.Automation;
	using Skyline.DataMiner.Core.DataMinerSystem.Automation;
	using Skyline.DataMiner.Core.DataMinerSystem.Common;
	using Skyline.DataMiner.Net.Messages;

	using ElementState = Skyline.DataMiner.Core.DataMinerSystem.Common.ElementState;

	/// <summary>
	/// Example: Mask/unmask the correlation base alarm based on the PLM activity status for the same entity (resource).
	/// </summary>
	public class Script
	{
		public enum PlmStatus
		{
			NA = -1,
			Scheduled,
			Active,
			Completed,
			Inactive,
			Expired,
		}

		public enum AlarmLevel
		{
			Critical = 1,
			Major = 2,
			Minor = 3,
			Warning = 4,
			Normal = 5,
		}

		// PLM element/table identifiers (these are fixed for the PLM app element).
		public static readonly string PlmProtocolName = "Skyline EPM Platform PLM";
		public static readonly int PlmOverviewTableId = 500;
		public static readonly int PlmOverviewResourcePid = 503;
		public static readonly int PlmOverviewStatusPid = 507;

		// Correlation passes the "base alarm details" into this script param.
		private const int CorrelationBaseAlarmDetailsParamId = 65006;

		// DataMiner alarm states: 8 = mask, 9 = unmask.
		private const int AlarmStateMask = 8;
		private const int AlarmStateUnmask = 9;

		/// <summary>
		/// The script entry point.
		/// </summary>
		/// <param name="engine">Link with SLAutomation process.</param>
		public void Run(IEngine engine)
		{
			try
			{
				RunSafe(engine);
			}
			catch (ScriptAbortException)
			{
				// Catch normal abort exceptions (engine.ExitFail or engine.ExitSuccess)
				throw; // Comment if it should be treated as a normal exit of the script.
			}
			catch (ScriptForceAbortException)
			{
				// Catch forced abort exceptions, caused via external maintenance messages.
				throw;
			}
			catch (ScriptTimeoutException)
			{
				// Catch timeout exceptions for when a script has been running for too long.
				throw;
			}
			catch (InteractiveUserDetachedException)
			{
				// Catch a user detaching from the interactive script by closing the window.
				// Only applicable for interactive scripts, can be removed for non-interactive scripts.
				throw;
			}
			catch (Exception e)
			{
				engine.ExitFail("Run|Something went wrong: " + e);
			}
		}

		private void RunSafe(IEngine engine)
		{
			// 1) Read the correlated/base alarm from the correlation rule trigger.
			if (!TryGetCorrelationAlarm(engine, out var alarm))
			{
				engine.GenerateInformation("No/invalid correlation base alarm details found in script param " + CorrelationBaseAlarmDetailsParamId + ".");
				return;
			}

			engine.GenerateInformation("Correlated alarm: " + alarm.DmaId + "/" + alarm.AlarmId + " entity: " + alarm.EntityName + " severity: " + alarm.Severity);

			// 2) Check PLM: do we have an ACTIVE activity for that same entity (resource)?
			var activePlmActivities = GetActivePlmActivities(engine, alarm.EntityName);
			bool shouldMask = activePlmActivities != null && activePlmActivities.Any();

			// 3) Apply masking decision on the base alarm.
			SetAlarmMasked(engine, alarm.DmaId, alarm.AlarmId, shouldMask);
			engine.GenerateInformation("Correlated alarm " + (shouldMask ? "masked" : "unmasked") + " (PLM active activities: " + (shouldMask ? "yes" : "no") + ").");
		}

		private static bool TryGetCorrelationAlarm(IEngine engine, out CorrelationAlarm alarm)
		{
			alarm = default(CorrelationAlarm);

			// The correlation rule provides the base alarm as a '|' separated string.
			ScriptParam param;
			try
			{
				param = engine.GetScriptParam(CorrelationBaseAlarmDetailsParamId);
			}
			catch
			{
				return false;
			}

			string alarmInfo = param?.Value;
			if (String.IsNullOrWhiteSpace(alarmInfo))
			{
				return false;
			}

			string[] parts = alarmInfo.Split('|');
			if (parts.Length < 8)
			{
				engine.GenerateInformation("Unexpected alarm format. Expected at least 8 '|' separated fields, got " + parts.Length + ". Value: " + alarmInfo);
				return false;
			}

			// Example value (single line): 10081108|13908|49|40114|NODE_A_0001|10081108|0|1|10|12|4.27 kbps|2026-01-21 21:45:19|-1|-1|-1|6|16|18|System||5|System Type||System Name||Customer||ETMS ID||Redundancy Type|Not Included|13908
			// Fields used by this script:
			// - parts[0] = Alarm ID
			// - parts[1] = DMA ID
			// - parts[4] = Entity name (used as PLM Resource)
			// - parts[7] = Severity (optional; only used for logging)
			if (!Int32.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var alarmId))
			{
				return false;
			}

			if (!Int32.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var dmaId))
			{
				return false;
			}

			string entityName = parts[4];
			if (String.IsNullOrWhiteSpace(entityName))
			{
				return false;
			}

			// Severity is logged for troubleshooting; masking logic does not depend on it.
			Int32.TryParse(parts[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out var severity);

			alarm = new CorrelationAlarm(dmaId, alarmId, severity, entityName);
			return true;
		}

		private static void SetAlarmMasked(IEngine engine, int dmaId, int alarmId, bool mask)
		{
			int state = mask ? AlarmStateMask : AlarmStateUnmask;

			// Mask/unmask the alarm via SLNet.
			var msg = new SetAlarmStateMessage(dmaId, alarmId, state, String.Empty);
			engine.SendSLNetMessage(msg);
		}

		private static IEnumerable<object[]> GetActivePlmActivities(IEngine engine, string entity)
		{
			// Find the active PLM element (Production).
			IDms thisDms = engine.GetDms();
			var plmElement = thisDms
				.GetElements()
				.FirstOrDefault(e => e.Protocol.Name == PlmProtocolName && e.Protocol.Version == "Production" && e.State == ElementState.Active);

			if (plmElement == null)
			{
				return Enumerable.Empty<object[]>();
			}

			// Filter PLM overview records by resource + status.
			var filter = new List<ColumnFilter>
			{
				new ColumnFilter { ComparisonOperator = ComparisonOperator.Equal, Pid = PlmOverviewResourcePid, Value = entity},
				new ColumnFilter { ComparisonOperator = ComparisonOperator.Equal, Pid = PlmOverviewStatusPid, Value = ((int)PlmStatus.Active).ToString()},
			};

			return plmElement.GetTable(PlmOverviewTableId).QueryData(filter);
		}

		private readonly struct CorrelationAlarm
		{
			public CorrelationAlarm(int dmaId, int alarmId, int severity, string entityName)
			{
				DmaId = dmaId;
				AlarmId = alarmId;
				Severity = severity;
				EntityName = entityName;
			}

			public int DmaId { get; }

			public int AlarmId { get; }

			public int Severity { get; }

			public string EntityName { get; }
		}
	}
}
