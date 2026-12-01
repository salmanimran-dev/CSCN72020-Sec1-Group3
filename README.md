HCRMS – Hospital Critical Room Monitoring System
HCRMS is a Windows desktop application that monitors environmental conditions in critical hospital rooms. It provides a live dashboard for sensor readings, highlights abnormal conditions, and records alarms so users can review and acknowledge them.
Features
- Three monitored rooms: ICU-01, NICU-01 and OR-01 (Operating Room). Users can switch between rooms from the dashboard.
- Seven sensor types per room: temperature, humidity, oxygen, air quality, room pressure, smoke and power supply.
- Live monitoring dashboard: displays the latest readings and their Normal, Warning, Critical or Failed status.
- Alarm management: raises alerts when readings cross configured limits, displays active alerts, and supports acknowledging individual or selected alarms.
- Alarm history: stores alarm details and acknowledgement status, including the acknowledgement time.
- Threshold settings and controls: supports configurable sensor warning and critical limits, plus room controllers such as HVAC, ventilation fans, humidifiers and dehumidifiers.
- Historical logging: stores sensor readings, alarms, threshold changes and system events in a local SQLite database.
- Reading sources: uses the built-in simulator by default, or reads timestamped CSV data when suitable files are provided.
Technology
- C# and .NET 10
- Windows Forms
- SQLite with Microsoft.Data.Sqlite
- MSTest for controller tests
Project Structure
HelloWorld/
├── HCRMS/
│   ├── Core/          # Monitoring, room setup and alarm management
│   ├── Data/          # Reading sources and SQLite database access
│   ├── Models/        # Rooms, sensors and device controllers
│   └── User Interface/# Dashboard and other application screens
├── ControllerTests/  # Controller unit tests
├── DatabaseTests/    # Database and monitoring tests
├── SensorIntegrationTests/
└── HCRMS.sln
Getting Started
Requirements
- Windows
- Visual Studio 2022 or later with the .NET desktop development workload
- .NET 10 SDK
Run the application
1. Clone or download this repository.
2. Open HelloWorld/HCRMS.sln in Visual Studio.
3. Set HCRMS as the startup project.
4. Build and run the solution.
The application opens directly to the SCADA dashboard. If no CSV input files are available, the built-in simulator supplies demonstration readings. The SQLite database is created locally when the monitoring system starts.
CSV input (optional)
Place .csv files in the application's SimulatedData folder. Each data row uses this format:
timestamp,roomId,sensorId,value
2026-11-20 08:00:00,ICU-01,TEMP-01,22.5
Use the room IDs ICU-01, NICU-01 or OR-01, and the relevant sensor IDs (for example, TEMP-01, HUM-01 and OXY-01). Rows with the same timestamp are treated as one set of readings.
Tests
The solution includes separate projects for controller tests, database/monitoring tests and sensor integration tests. Open the solution in Visual Studio and run the available tests through Test Explorer. The database test project is a console-based test harness and can be run separately.
This project was developed as part of the CSCN72020 course group project.
