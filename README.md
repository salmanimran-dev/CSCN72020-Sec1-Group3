# HCRMS | Hospital Critical Room Monitoring System

![C#](https://img.shields.io/badge/C%23-.NET%2010-512BD4)
![WinForms](https://img.shields.io/badge/UI-WinForms-blue)
![SQLite](https://img.shields.io/badge/Database-SQLite-003B57)
![Coverage](https://img.shields.io/badge/Line%20Coverage-80.4%25-brightgreen)
![Tests](https://img.shields.io/badge/Tests%20and%20Checks-286%20Passed-brightgreen)

## Overview

HCRMS is a Windows desktop application designed to monitor and manage environmental conditions in critical hospital rooms. It combines real-time monitoring, alarm management, equipment control and historical data into a centralized, interactive platform.

The system monitors 21 simulated sensors across three hospital rooms: ICU, NICU and Operating Room.

## Key Features

- **Live Dashboard:** Real-time sensor readings with Normal, Warning, Critical and Failed status indicators.
- **Alarm Management:** Automatic alert detection, alarm acknowledgement and alarm history.
- **Equipment Controls:** Interactive HVAC, ventilation, humidifier and dehumidifier controls, including automatic responses.
- **Threshold Settings:** Configurable warning and critical limits with input validation.
- **Historical Data:** Persistent sensor readings and trend visualization.
- **Event and Command Logs:** Automatic tracking of system activities, user commands and execution results.
- **Role-Based Access:** User sign-in and role-specific functionality.
- **Sensor Simulation:** Built-in simulated readings and CSV input support.

## Technical Implementation

The application follows a modular architecture that separates the user interface, business logic, device models and database operations.

| Technology | Purpose |
|---|---|
| C# / .NET 10 | Application development |
| Windows Forms | Desktop user interface |
| SQLite | Persistent data storage |
| MSTest | Automated testing |
| Coverlet & ReportGenerator | Code coverage analysis |
| Figma | UI/UX design |
| Git & GitHub | Version control |

The SQLite database contains seven tables: Rooms, Devices, Thresholds, Readings, Alarms, Events and Commands. It supports parameterized queries, transactions and temporary write queuing to handle database availability issues.

## Testing & Code Coverage

Unit and integration tests cover sensor behaviour, equipment controllers, alarm management, database operations, input validation and user interface workflows.

| Metric | Result |
|---|---:|
| MSTest tests passed | 160 |
| Database checks passed | 126 |
| Total passed | **286** |
| Failed | **0** |
| Line coverage | **80.4%** |
| Branch coverage | **67.0%** |

## Project Structure

```
HelloWorld/
├── HCRMS/
│   ├── Core/
│   ├── Data/
│   ├── Models/
│   └── User Interface/
├── ControllerTests/
├── DatabaseTests/
├── SensorIntegrationTests/
└── HCRMS.sln
```

## Getting Started

**Requirements:** Windows, Visual Studio and .NET 10 SDK.

1. Clone the repository.
2. Open `HelloWorld/HCRMS.sln` in Visual Studio.
3. Set HCRMS as the startup project.
4. Build and run the application.

The SQLite database is initialized automatically, and the built-in simulator provides sensor readings.

### Running Tests

From the `HelloWorld` directory:

```bash
dotnet test ControllerTests/ControllerTests.csproj
dotnet run --project DatabaseTests/DatabaseTests.csproj
```

## Future Improvements

- Physical sensor and IoT integration.
- Remote monitoring and centralized data storage.
- Enhanced authentication and security.
- Exportable historical reports.

## About the Project

Developed by **Runtime Crew** as part of the CSCN72020 group project at Conestoga College, following iterative Agile development practices.

HCRMS is an academic prototype and is not intended for clinical deployment.
