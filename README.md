# HCRMS – Hospital Critical Room Monitoring System

HCRMS is a Windows desktop application designed to monitor environmental conditions in critical hospital rooms. It provides a live dashboard for sensor readings, highlights abnormal conditions, and allows users to manage and acknowledge alarms.

## Features

- **Three monitored rooms:** ICU-01, NICU-01 and OR-01 (Operating Room). Users can switch between rooms through the dashboard.
- **Seven sensor types per room:** Temperature, humidity, oxygen, air quality, room pressure, smoke and power supply.
- **Live monitoring dashboard:** Displays the latest sensor readings with Normal, Warning, Critical or Failed status.
- **Alarm management:** Generates alerts when sensor readings cross configured limits and allows users to acknowledge individual or selected alarms.
- **Alarm history:** Records alarm details, acknowledgement status and acknowledgement timestamps.
- **Controls and thresholds:** Supports configurable warning and critical limits, along with room controllers such as HVAC, ventilation fans, humidifiers and dehumidifiers.
- **Historical data logging:** Stores sensor readings, alarms, threshold changes and system events in a local SQLite database.
- **Sensor reading sources:** Supports built-in simulated readings and timestamped CSV input files.

## Technologies Used

- C# and .NET 10
- Windows Forms
- SQLite (`Microsoft.Data.Sqlite`)
- MSTest

## Project Structure

```text
HelloWorld/
├── HCRMS/
│   ├── Core/                   # Monitoring, room setup and alarm management
│   ├── Data/                   # Reading sources and database operations
│   ├── Models/                 # Rooms, sensors and device controllers
│   └── User Interface/         # Dashboard and application screens
├── ControllerTests/            # Controller tests
├── DatabaseTests/              # Database and monitoring tests
├── SensorIntegrationTests/     # Sensor integration tests
└── HCRMS.sln
```

## Getting Started

### Requirements

- Windows
- Visual Studio 2022 or later with the **.NET desktop development** workload
- .NET 10 SDK

### Running the Application

1. Clone or download this repository.
2. Open `HelloWorld/HCRMS.sln` in Visual Studio.
3. Set **HCRMS** as the startup project.
4. Build and run the solution.

The application opens on the monitoring dashboard. If no CSV input files are available, the built-in simulator provides demonstration sensor readings. The SQLite database is created locally when the monitoring system starts.

### Optional CSV Input

CSV files can be placed in the application's `SimulatedData` folder.

Expected format:

```csv
timestamp,roomId,sensorId,value
2026-11-20 08:00:00,ICU-01,TEMP-01,22.5
```

Supported room IDs include `ICU-01`, `NICU-01` and `OR-01`.

## Testing

The solution includes separate projects for controller tests, database and monitoring tests, and sensor integration tests.

Open the solution in Visual Studio and run the available tests through **Test Explorer**. The database test project is a console-based test harness and can be run separately.

---

Developed as part of the **CSCN72020** group project.
