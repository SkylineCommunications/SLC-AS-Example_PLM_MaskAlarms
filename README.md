# SLC-AS-Example_PLM_MaskAlarms

Example Automation script that masks/unmasks correlation base alarms based on active PLM (Planned Maintenance) activities for the same entity.

## Overview

This script is triggered by a **Correlation rule**. When an alarm matches the correlation filter, the script:

1. Reads the base alarm details from the correlation trigger.
2. Extracts the **entity name** (key/display key of the alarmed row or standalone parameter).
3. Queries the **PLM Overview table** for any **Active** activity matching that entity.
4. **Masks** the alarm if an active PLM activity exists; otherwise leaves it **unmasked**.

## Prerequisites

- [DataMiner Planned Maintenance Tool](https://catalog.dataminer.services/details/88b1f821-bf68-4f4b-a244-6a547b087cd2) installed and running (Production version, Active state).
- The PLM **Resource** column must contain the same entity name as the alarm's key/display key.

## Setup Instructions

### 1. Deploy the Automation Script

Import this Automation script into your DataMiner system.

### 2. Create a Correlation Rule

1. Open **Cube** > **Apps** > **Correlation**.
2. Create a new Correlation rule.
3. Configure **Alarm Filters** to match the alarms you want to evaluate:
   - Filter by protocol, element, parameter, severity, etc.
   - This limits which alarms trigger the script (not every alarm in the system).

### 3. Set the Correlation Action

1. In the Correlation rule, go to **Actions**.
2. Add action: **Run Automation script**.
3. Select this script (`SLC-AS-Example_PLM_MaskAlarms`).

### 4. Enable the Correlation Rule

Save and enable the rule. When a matching alarm occurs, the script will automatically check PLM and mask/unmask accordingly.

## How It Works

The Correlation rule provides the base alarm details via script parameter `65006` as a `|` separated string.

Example value:
10081108|13908|49|40114|NODE_A_0001|10081108|0|1|10|12|4.27 kbps|2026-01-21 21:45:19|...

Fields used by this script:

| Index | Field | Description |
|-------|-------|-------------|
| 0 | Alarm ID | Unique alarm identifier |
| 1 | DMA ID | DataMiner Agent ID |
| 4 | Entity Name | Key/display key (used as PLM Resource) |
| 7 | Severity | Alarm severity (for logging only) |

## Customization

- Adjust the **Alarm Filters** in the Correlation rule to target specific elements or parameters.
- Modify the script if your entity name is at a different index in the alarm string.
- The script can be extended to support timed masking based on PLM activity duration.
