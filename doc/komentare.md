# Komentáře v kódu — stav (generováno)

> Generuje `dotnet run tools/komentare.cs`. Varování kompilátoru k XML dokumentaci jsou z audit
> buildu (`-p:ArbotDocAudit=true`; celé řešení pod x64 a `ARBot.Headless` pod OrangePI), zbytek je rozbor zdrojáků Roslynem.
> **Neupravovat ručně.**
> Plán a pravidla: [plan-komentare-kodu.md](plan-komentare-kodu.md). `ThirdParty/`, `bin/` a `obj/`
> se neměří. CS1591 = veřejný typ nebo člen bez XML dokumentace; vadné = CS1570–CS1574, CS1587 a další
> (komentář, který neodpovídá kódu).

## Souhrn po projektech

Počty v řádcích knihoven (CS1591) a všech projektů (vadné XML) jsou laťka ratchetu v CI
(`dotnet run tools/komentare.cs --check`): nesmí vzrůst. Testy jsou z CS1591 vyjmuté.

| skupina | projekt | souborů | řádků kódu | `///` na 100 ř. kódu | CS1591 | vadné XML | metody ≥ 40 ř. bez komentáře |
|---|---|---:|---:|---:|---:|---:|---:|
| knihovny | ARBot.Common | 288 | 29 770 | 47,8 | 883 | 0 | 13 |
| knihovny | ARBot.HAL | 42 | 3 423 | 42,8 | 82 | 0 | 1 |
| knihovny | ARBot.HALArmbian | 6 | 866 | 57,7 | 0 | 0 | 0 |
| knihovny | ARBot.HALWindows | 4 | 720 | 37,2 | 12 | 0 | 0 |
| knihovny | ARBot.Runtime | 18 | 4 735 | 39,7 | 28 | 0 | 0 |
| **knihovny celkem** |  | 358 | 39 514 | 46,4 | 1 005 | 0 | 14 |
| aplikace a nástroje | ARBot | 78 | 10 933 | 21,4 | 221 | 0 | 2 |
| aplikace a nástroje | ARBot.Analyze | 58 | 21 573 | 13,9 | 75 | 0 | 11 |
| aplikace a nástroje | ARBot.Headless | 1 | 210 | 12,9 | 0 | 0 | 0 |
| aplikace a nástroje | ARBot.Record | 1 | 101 | 8,9 | 0 | 0 | 0 |
| **aplikace a nástroje celkem** |  | 138 | 32 817 | 16,4 | 296 | 0 | 13 |
| testy | ARBot.Common.Tests | 212 | 30 562 | 13,9 | 0 | 0 | 7 |
| testy | ARBot.HAL.Tests | 30 | 3 172 | 14,2 | 0 | 0 | 0 |
| testy | ARBot.Runtime.Tests | 17 | 2 428 | 12,9 | 0 | 0 | 0 |
| **testy celkem** |  | 259 | 36 162 | 13,9 | 0 | 0 | 7 |
| **celkem** |  | 755 | 108 493 | 26,5 | 1 301 | 0 | 34 |

## Nejvíc chybějící XML dokumentace (CS1591, bez testů)

| CS1591 | soubor |
|---:|---|
| 51 | [ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs) |
| 47 | [ARBot.Common/Fusion/Measurements.cs](../Src/ARBot.Common/Fusion/Measurements.cs) |
| 46 | [ARBot.Common/Logs/Message.cs](../Src/ARBot.Common/Logs/Message.cs) |
| 23 | [ARBot.Common/Logs/PerfMsg.cs](../Src/ARBot.Common/Logs/PerfMsg.cs) |
| 21 | [ARBot.Common/Missions/MissionState.cs](../Src/ARBot.Common/Missions/MissionState.cs) |
| 21 | [ARBot.Runtime/Robot/ARBotHW.cs](../Src/ARBot.Runtime/Robot/ARBotHW.cs) |
| 20 | [ARBot.Common/Maps/OsmNav/Osm/OsmXmlReader.cs](../Src/ARBot.Common/Maps/OsmNav/Osm/OsmXmlReader.cs) |
| 18 | [ARBot.Common/Common/DrawEngine.cs](../Src/ARBot.Common/Common/DrawEngine.cs) |
| 18 | [ARBot.Common/Common/Point4D.cs](../Src/ARBot.Common/Common/Point4D.cs) |
| 18 | [ARBot.HAL/Devices/GPS/uBlox/PVTMessage.cs](../Src/ARBot.HAL/Devices/GPS/uBlox/PVTMessage.cs) |
| 17 | [ARBot.Common/Algorithms/ComputeUnit/ComputeInfo.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/ComputeInfo.cs) |
| 17 | [ARBot.Common/Common/Image.cs](../Src/ARBot.Common/Common/Image.cs) |
| 16 | [ARBot.Analyze/MontazReport.cs](../Src/ARBot.Analyze/MontazReport.cs) |
| 16 | [ARBot.Common/Algorithms/ComputeUnit/PlaneParams.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/PlaneParams.cs) |
| 16 | [ARBot.Common/Models/YawPitchRoll.cs](../Src/ARBot.Common/Models/YawPitchRoll.cs) |
| 15 | [ARBot.Common/Logs/MapMsg.cs](../Src/ARBot.Common/Logs/MapMsg.cs) |
| 15 | [ARBot.Common/Rendering/PlanViewRenderer.cs](../Src/ARBot.Common/Rendering/PlanViewRenderer.cs) |
| 15 | [ARBot/Diagnostics/SelfTest.cs](../Src/ARBot/Diagnostics/SelfTest.cs) |
| 14 | [ARBot.Analyze/ZasekReport.cs](../Src/ARBot.Analyze/ZasekReport.cs) |
| 14 | [ARBot.Common/Common/Color.cs](../Src/ARBot.Common/Common/Color.cs) |
| 14 | [ARBot.Common/Devices/BmsProtection.cs](../Src/ARBot.Common/Devices/BmsProtection.cs) |
| 14 | [ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs](../Src/ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs) |
| 14 | [ARBot.HAL/Devices/Bms/JbdProtocol.cs](../Src/ARBot.HAL/Devices/Bms/JbdProtocol.cs) |
| 14 | [ARBot/ViewModels/TelemetryDocument.cs](../Src/ARBot/ViewModels/TelemetryDocument.cs) |
| 13 | [ARBot.Common/Devices/SensorBase.cs](../Src/ARBot.Common/Devices/SensorBase.cs) |
| 13 | [ARBot.Common/Maps/OsmNav/Osm/TravelProfile.cs](../Src/ARBot.Common/Maps/OsmNav/Osm/TravelProfile.cs) |
| 12 | [ARBot.Common/Common/RGB.cs](../Src/ARBot.Common/Common/RGB.cs) |
| 12 | [ARBot.Common/Fusion/EKFModel.cs](../Src/ARBot.Common/Fusion/EKFModel.cs) |
| 12 | [ARBot.Common/Maps/OsmNav/Graph/RoadNetwork.cs](../Src/ARBot.Common/Maps/OsmNav/Graph/RoadNetwork.cs) |
| 12 | [ARBot.HALWindows/Devices/Joystick/Joystick.cs](../Src/ARBot.HALWindows/Devices/Joystick/Joystick.cs) |

## CS1591 po souborech v knihovnách (151 souborů)

Úplný výčet. Když `--check` najde v knihovně víc CS1591 než v laťce, vypíše podle něj soubory,
kde počet vzrostl. Rozhoduje ale počet za projekt (přesun členu mezi soubory chybou není).

<details><summary>Rozbalit</summary>

| CS1591 | soubor |
|---:|---|
| 11 | [ARBot.Common/Algorithms/ComputeUnit/AggregateItem.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/AggregateItem.cs) |
| 17 | [ARBot.Common/Algorithms/ComputeUnit/ComputeInfo.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/ComputeInfo.cs) |
| 11 | [ARBot.Common/Algorithms/ComputeUnit/IComputeUnit.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/IComputeUnit.cs) |
| 51 | [ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs) |
| 16 | [ARBot.Common/Algorithms/ComputeUnit/PlaneParams.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/PlaneParams.cs) |
| 2 | [ARBot.Common/Algorithms/ML/RANSAC.cs](../Src/ARBot.Common/Algorithms/ML/RANSAC.cs) |
| 2 | [ARBot.Common/Calibration/MagCalCollector.cs](../Src/ARBot.Common/Calibration/MagCalCollector.cs) |
| 2 | [ARBot.Common/Calibration/MagCalCoverage.cs](../Src/ARBot.Common/Calibration/MagCalCoverage.cs) |
| 2 | [ARBot.Common/Calibration/MagCalResult.cs](../Src/ARBot.Common/Calibration/MagCalResult.cs) |
| 11 | [ARBot.Common/Common/BGR.cs](../Src/ARBot.Common/Common/BGR.cs) |
| 11 | [ARBot.Common/Common/BGR32.cs](../Src/ARBot.Common/Common/BGR32.cs) |
| 8 | [ARBot.Common/Common/BackProject.cs](../Src/ARBot.Common/Common/BackProject.cs) |
| 14 | [ARBot.Common/Common/Color.cs](../Src/ARBot.Common/Common/Color.cs) |
| 1 | [ARBot.Common/Common/Conversions.cs](../Src/ARBot.Common/Common/Conversions.cs) |
| 18 | [ARBot.Common/Common/DrawEngine.cs](../Src/ARBot.Common/Common/DrawEngine.cs) |
| 10 | [ARBot.Common/Common/Gray.cs](../Src/ARBot.Common/Common/Gray.cs) |
| 8 | [ARBot.Common/Common/Gray16.cs](../Src/ARBot.Common/Common/Gray16.cs) |
| 8 | [ARBot.Common/Common/Gray32.cs](../Src/ARBot.Common/Common/Gray32.cs) |
| 17 | [ARBot.Common/Common/Image.cs](../Src/ARBot.Common/Common/Image.cs) |
| 9 | [ARBot.Common/Common/Point.cs](../Src/ARBot.Common/Common/Point.cs) |
| 18 | [ARBot.Common/Common/Point4D.cs](../Src/ARBot.Common/Common/Point4D.cs) |
| 12 | [ARBot.Common/Common/RGB.cs](../Src/ARBot.Common/Common/RGB.cs) |
| 3 | [ARBot.Common/Common/RegresionMode.cs](../Src/ARBot.Common/Common/RegresionMode.cs) |
| 3 | [ARBot.Common/Communication/MessageIndex.cs](../Src/ARBot.Common/Communication/MessageIndex.cs) |
| 5 | [ARBot.Common/Communication/MessageReader.cs](../Src/ARBot.Common/Communication/MessageReader.cs) |
| 5 | [ARBot.Common/Communication/MessageWriter.cs](../Src/ARBot.Common/Communication/MessageWriter.cs) |
| 8 | [ARBot.Common/Configuration/Param.cs](../Src/ARBot.Common/Configuration/Param.cs) |
| 1 | [ARBot.Common/Configuration/ParamFile.cs](../Src/ARBot.Common/Configuration/ParamFile.cs) |
| 4 | [ARBot.Common/Configuration/ParamParsers.cs](../Src/ARBot.Common/Configuration/ParamParsers.cs) |
| 4 | [ARBot.Common/Configuration/ParamStore.cs](../Src/ARBot.Common/Configuration/ParamStore.cs) |
| 7 | [ARBot.Common/Configuration/Profile.cs](../Src/ARBot.Common/Configuration/Profile.cs) |
| 2 | [ARBot.Common/Coordinates/CameraProjection.cs](../Src/ARBot.Common/Coordinates/CameraProjection.cs) |
| 10 | [ARBot.Common/Coordinates/ECEF.cs](../Src/ARBot.Common/Coordinates/ECEF.cs) |
| 3 | [ARBot.Common/Coordinates/Ellipsoid.cs](../Src/ARBot.Common/Coordinates/Ellipsoid.cs) |
| 1 | [ARBot.Common/Coordinates/GeoReference.cs](../Src/ARBot.Common/Coordinates/GeoReference.cs) |
| 9 | [ARBot.Common/Coordinates/Intrinsics.cs](../Src/ARBot.Common/Coordinates/Intrinsics.cs) |
| 9 | [ARBot.Common/Coordinates/Transformation.cs](../Src/ARBot.Common/Coordinates/Transformation.cs) |
| 14 | [ARBot.Common/Devices/BmsProtection.cs](../Src/ARBot.Common/Devices/BmsProtection.cs) |
| 3 | [ARBot.Common/Devices/CameraFrame.cs](../Src/ARBot.Common/Devices/CameraFrame.cs) |
| 2 | [ARBot.Common/Devices/GPSState.cs](../Src/ARBot.Common/Devices/GPSState.cs) |
| 1 | [ARBot.Common/Devices/MotorStateBase.cs](../Src/ARBot.Common/Devices/MotorStateBase.cs) |
| 13 | [ARBot.Common/Devices/SensorBase.cs](../Src/ARBot.Common/Devices/SensorBase.cs) |
| 2 | [ARBot.Common/Diagnostics/BatteryMonitor.cs](../Src/ARBot.Common/Diagnostics/BatteryMonitor.cs) |
| 8 | [ARBot.Common/Diagnostics/MagTrace.cs](../Src/ARBot.Common/Diagnostics/MagTrace.cs) |
| 2 | [ARBot.Common/Diagnostics/Odometer.cs](../Src/ARBot.Common/Diagnostics/Odometer.cs) |
| 1 | [ARBot.Common/Diagnostics/PerfCollector.cs](../Src/ARBot.Common/Diagnostics/PerfCollector.cs) |
| 1 | [ARBot.Common/Diagnostics/StageStats.cs](../Src/ARBot.Common/Diagnostics/StageStats.cs) |
| 2 | [ARBot.Common/Diagnostics/StuckMonitor.cs](../Src/ARBot.Common/Diagnostics/StuckMonitor.cs) |
| 8 | [ARBot.Common/Diagnostics/TickStats.cs](../Src/ARBot.Common/Diagnostics/TickStats.cs) |
| 2 | [ARBot.Common/Diagnostics/WheelSlipMonitor.cs](../Src/ARBot.Common/Diagnostics/WheelSlipMonitor.cs) |
| 7 | [ARBot.Common/Export/GpxExport.cs](../Src/ARBot.Common/Export/GpxExport.cs) |
| 6 | [ARBot.Common/Fusion/AsyncFusionEngine.cs](../Src/ARBot.Common/Fusion/AsyncFusionEngine.cs) |
| 12 | [ARBot.Common/Fusion/EKFModel.cs](../Src/ARBot.Common/Fusion/EKFModel.cs) |
| 6 | [ARBot.Common/Fusion/Ekf.cs](../Src/ARBot.Common/Fusion/Ekf.cs) |
| 8 | [ARBot.Common/Fusion/FusionConfig.cs](../Src/ARBot.Common/Fusion/FusionConfig.cs) |
| 47 | [ARBot.Common/Fusion/Measurements.cs](../Src/ARBot.Common/Fusion/Measurements.cs) |
| 1 | [ARBot.Common/Fusion/RobotState.cs](../Src/ARBot.Common/Fusion/RobotState.cs) |
| 1 | [ARBot.Common/Fusion/SlipDetector.cs](../Src/ARBot.Common/Fusion/SlipDetector.cs) |
| 1 | [ARBot.Common/Localization/CorridorFinder.cs](../Src/ARBot.Common/Localization/CorridorFinder.cs) |
| 3 | [ARBot.Common/Localization/EdgeAssociator.cs](../Src/ARBot.Common/Localization/EdgeAssociator.cs) |
| 1 | [ARBot.Common/Localization/RoadWidthEstimator.cs](../Src/ARBot.Common/Localization/RoadWidthEstimator.cs) |
| 5 | [ARBot.Common/Logs/DriveCommandMsg.cs](../Src/ARBot.Common/Logs/DriveCommandMsg.cs) |
| 1 | [ARBot.Common/Logs/Extensions.cs](../Src/ARBot.Common/Logs/Extensions.cs) |
| 4 | [ARBot.Common/Logs/FreeRunMsg.cs](../Src/ARBot.Common/Logs/FreeRunMsg.cs) |
| 2 | [ARBot.Common/Logs/GlobalNavMsg.cs](../Src/ARBot.Common/Logs/GlobalNavMsg.cs) |
| 4 | [ARBot.Common/Logs/GraphNavigationMsg.cs](../Src/ARBot.Common/Logs/GraphNavigationMsg.cs) |
| 5 | [ARBot.Common/Logs/GroundTruthMsg.cs](../Src/ARBot.Common/Logs/GroundTruthMsg.cs) |
| 2 | [ARBot.Common/Logs/INamedMessage.cs](../Src/ARBot.Common/Logs/INamedMessage.cs) |
| 3 | [ARBot.Common/Logs/ImageMsg.cs](../Src/ARBot.Common/Logs/ImageMsg.cs) |
| 8 | [ARBot.Common/Logs/Info.cs](../Src/ARBot.Common/Logs/Info.cs) |
| 5 | [ARBot.Common/Logs/LocalPlanMsg.cs](../Src/ARBot.Common/Logs/LocalPlanMsg.cs) |
| 1 | [ARBot.Common/Logs/MagCalMsg.cs](../Src/ARBot.Common/Logs/MagCalMsg.cs) |
| 3 | [ARBot.Common/Logs/MapCorrelationMsg.cs](../Src/ARBot.Common/Logs/MapCorrelationMsg.cs) |
| 15 | [ARBot.Common/Logs/MapMsg.cs](../Src/ARBot.Common/Logs/MapMsg.cs) |
| 3 | [ARBot.Common/Logs/MeasurementDiagMsg.cs](../Src/ARBot.Common/Logs/MeasurementDiagMsg.cs) |
| 46 | [ARBot.Common/Logs/Message.cs](../Src/ARBot.Common/Logs/Message.cs) |
| 11 | [ARBot.Common/Logs/MissionMsg.cs](../Src/ARBot.Common/Logs/MissionMsg.cs) |
| 5 | [ARBot.Common/Logs/OccupancyGridMsg.cs](../Src/ARBot.Common/Logs/OccupancyGridMsg.cs) |
| 23 | [ARBot.Common/Logs/PerfMsg.cs](../Src/ARBot.Common/Logs/PerfMsg.cs) |
| 5 | [ARBot.Common/Logs/QrCodeMsg.cs](../Src/ARBot.Common/Logs/QrCodeMsg.cs) |
| 4 | [ARBot.Common/Logs/RoadCorridorMsg.cs](../Src/ARBot.Common/Logs/RoadCorridorMsg.cs) |
| 6 | [ARBot.Common/Logs/RobotStateMsg.cs](../Src/ARBot.Common/Logs/RobotStateMsg.cs) |
| 5 | [ARBot.Common/Logs/StuckMsg.cs](../Src/ARBot.Common/Logs/StuckMsg.cs) |
| 1 | [ARBot.Common/Logs/TrackMsg.cs](../Src/ARBot.Common/Logs/TrackMsg.cs) |
| 5 | [ARBot.Common/Logs/WheelSlipMsg.cs](../Src/ARBot.Common/Logs/WheelSlipMsg.cs) |
| 14 | [ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs](../Src/ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs) |
| 2 | [ARBot.Common/Maps/OsmNav/Colider/ObstacleCollisionDetector.cs](../Src/ARBot.Common/Maps/OsmNav/Colider/ObstacleCollisionDetector.cs) |
| 1 | [ARBot.Common/Maps/OsmNav/Colider/TrajectoryPredictor.cs](../Src/ARBot.Common/Maps/OsmNav/Colider/TrajectoryPredictor.cs) |
| 6 | [ARBot.Common/Maps/OsmNav/Graph/Edge.cs](../Src/ARBot.Common/Maps/OsmNav/Graph/Edge.cs) |
| 3 | [ARBot.Common/Maps/OsmNav/Graph/Node.cs](../Src/ARBot.Common/Maps/OsmNav/Graph/Node.cs) |
| 12 | [ARBot.Common/Maps/OsmNav/Graph/RoadNetwork.cs](../Src/ARBot.Common/Maps/OsmNav/Graph/RoadNetwork.cs) |
| 3 | [ARBot.Common/Maps/OsmNav/Navigation/EdgeClosure.cs](../Src/ARBot.Common/Maps/OsmNav/Navigation/EdgeClosure.cs) |
| 6 | [ARBot.Common/Maps/OsmNav/Navigation/NavigationFix.cs](../Src/ARBot.Common/Maps/OsmNav/Navigation/NavigationFix.cs) |
| 2 | [ARBot.Common/Maps/OsmNav/Navigation/Navigator.cs](../Src/ARBot.Common/Maps/OsmNav/Navigation/Navigator.cs) |
| 5 | [ARBot.Common/Maps/OsmNav/Navigation/SignApplier.cs](../Src/ARBot.Common/Maps/OsmNav/Navigation/SignApplier.cs) |
| 1 | [ARBot.Common/Maps/OsmNav/Osm/GraphBuilder.cs](../Src/ARBot.Common/Maps/OsmNav/Osm/GraphBuilder.cs) |
| 1 | [ARBot.Common/Maps/OsmNav/Osm/NetworkIslands.cs](../Src/ARBot.Common/Maps/OsmNav/Osm/NetworkIslands.cs) |
| 20 | [ARBot.Common/Maps/OsmNav/Osm/OsmXmlReader.cs](../Src/ARBot.Common/Maps/OsmNav/Osm/OsmXmlReader.cs) |
| 13 | [ARBot.Common/Maps/OsmNav/Osm/TravelProfile.cs](../Src/ARBot.Common/Maps/OsmNav/Osm/TravelProfile.cs) |
| 10 | [ARBot.Common/Maps/OsmNav/Routing/GoalField.cs](../Src/ARBot.Common/Maps/OsmNav/Routing/GoalField.cs) |
| 2 | [ARBot.Common/Maps/OsmNav/Routing/Router.cs](../Src/ARBot.Common/Maps/OsmNav/Routing/Router.cs) |
| 1 | [ARBot.Common/Missions/MagCalMission.cs](../Src/ARBot.Common/Missions/MagCalMission.cs) |
| 1 | [ARBot.Common/Missions/MissionSeams.cs](../Src/ARBot.Common/Missions/MissionSeams.cs) |
| 21 | [ARBot.Common/Missions/MissionState.cs](../Src/ARBot.Common/Missions/MissionState.cs) |
| 4 | [ARBot.Common/Models/IMUState.cs](../Src/ARBot.Common/Models/IMUState.cs) |
| 8 | [ARBot.Common/Models/IModelState.cs](../Src/ARBot.Common/Models/IModelState.cs) |
| 16 | [ARBot.Common/Models/YawPitchRoll.cs](../Src/ARBot.Common/Models/YawPitchRoll.cs) |
| 1 | [ARBot.Common/Occupancy/LocalNavigator.cs](../Src/ARBot.Common/Occupancy/LocalNavigator.cs) |
| 3 | [ARBot.Common/Regulators/LatencyMotionProfile.cs](../Src/ARBot.Common/Regulators/LatencyMotionProfile.cs) |
| 2 | [ARBot.Common/Regulators/PathSegment.cs](../Src/ARBot.Common/Regulators/PathSegment.cs) |
| 1 | [ARBot.Common/Regulators/PointRegulator.cs](../Src/ARBot.Common/Regulators/PointRegulator.cs) |
| 1 | [ARBot.Common/Regulators/RegulatorResult.cs](../Src/ARBot.Common/Regulators/RegulatorResult.cs) |
| 8 | [ARBot.Common/Regulators/RegulatorWayPoint.cs](../Src/ARBot.Common/Regulators/RegulatorWayPoint.cs) |
| 6 | [ARBot.Common/Regulators/SqrtMotionProfile.cs](../Src/ARBot.Common/Regulators/SqrtMotionProfile.cs) |
| 6 | [ARBot.Common/Regulators/TrapezoidMotionProfile.cs](../Src/ARBot.Common/Regulators/TrapezoidMotionProfile.cs) |
| 1 | [ARBot.Common/Rendering/GoalZones.cs](../Src/ARBot.Common/Rendering/GoalZones.cs) |
| 15 | [ARBot.Common/Rendering/PlanViewRenderer.cs](../Src/ARBot.Common/Rendering/PlanViewRenderer.cs) |
| 7 | [ARBot.Common/Runtime/ComparisonTarget.cs](../Src/ARBot.Common/Runtime/ComparisonTarget.cs) |
| 1 | [ARBot.Common/Runtime/StopHold.cs](../Src/ARBot.Common/Runtime/StopHold.cs) |
| 1 | [ARBot.Common/Runtime/VirtualClock.cs](../Src/ARBot.Common/Runtime/VirtualClock.cs) |
| 5 | [ARBot.Common/Vision/GroundPlaneMount.cs](../Src/ARBot.Common/Vision/GroundPlaneMount.cs) |
| 8 | [ARBot.Common/Vision/ImageLayer.cs](../Src/ARBot.Common/Vision/ImageLayer.cs) |
| 1 | [ARBot.Common/Vision/MessageImageLayers.cs](../Src/ARBot.Common/Vision/MessageImageLayers.cs) |
| 1 | [ARBot.Common/Vision/PolarTraversabilityGrid.cs](../Src/ARBot.Common/Vision/PolarTraversabilityGrid.cs) |
| 5 | [ARBot.Common/Vision/SceneProfile.cs](../Src/ARBot.Common/Vision/SceneProfile.cs) |
| 1 | [ARBot.Common/Vision/Synthetic/SyntheticFrameRenderer.cs](../Src/ARBot.Common/Vision/Synthetic/SyntheticFrameRenderer.cs) |
| 1 | [ARBot.HAL/CameraSettings.cs](../Src/ARBot.HAL/CameraSettings.cs) |
| 3 | [ARBot.HAL/Devices/AHRS/VN100IMUBinary.cs](../Src/ARBot.HAL/Devices/AHRS/VN100IMUBinary.cs) |
| 1 | [ARBot.HAL/Devices/AHRS/VirtualMagCalControl.cs](../Src/ARBot.HAL/Devices/AHRS/VirtualMagCalControl.cs) |
| 1 | [ARBot.HAL/Devices/AHRS/VnMagCalControl.cs](../Src/ARBot.HAL/Devices/AHRS/VnMagCalControl.cs) |
| 14 | [ARBot.HAL/Devices/Bms/JbdProtocol.cs](../Src/ARBot.HAL/Devices/Bms/JbdProtocol.cs) |
| 1 | [ARBot.HAL/Devices/Bms/VirtualBms.cs](../Src/ARBot.HAL/Devices/Bms/VirtualBms.cs) |
| 4 | [ARBot.HAL/Devices/Camera/VycetZarizeni.cs](../Src/ARBot.HAL/Devices/Camera/VycetZarizeni.cs) |
| 6 | [ARBot.HAL/Devices/GPS/uBlox/POSLLHMessage.cs](../Src/ARBot.HAL/Devices/GPS/uBlox/POSLLHMessage.cs) |
| 18 | [ARBot.HAL/Devices/GPS/uBlox/PVTMessage.cs](../Src/ARBot.HAL/Devices/GPS/uBlox/PVTMessage.cs) |
| 11 | [ARBot.HAL/Devices/GPS/uBlox/UBXMessage.cs](../Src/ARBot.HAL/Devices/GPS/uBlox/UBXMessage.cs) |
| 2 | [ARBot.HAL/Devices/GPS/uBlox/uBloxGps.cs](../Src/ARBot.HAL/Devices/GPS/uBlox/uBloxGps.cs) |
| 2 | [ARBot.HAL/Devices/MotorDriver/SDC2160.cs](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160.cs) |
| 1 | [ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs) |
| 8 | [ARBot.HAL/Devices/NeoPixel/SpiNeoPixelDriver.cs](../Src/ARBot.HAL/Devices/NeoPixel/SpiNeoPixelDriver.cs) |
| 1 | [ARBot.HAL/Devices/Uart/Uart.cs](../Src/ARBot.HAL/Devices/Uart/Uart.cs) |
| 1 | [ARBot.HAL/IGPS.cs](../Src/ARBot.HAL/IGPS.cs) |
| 7 | [ARBot.HAL/IJoystick.cs](../Src/ARBot.HAL/IJoystick.cs) |
| 12 | [ARBot.HALWindows/Devices/Joystick/Joystick.cs](../Src/ARBot.HALWindows/Devices/Joystick/Joystick.cs) |
| 21 | [ARBot.Runtime/Robot/ARBotHW.cs](../Src/ARBot.Runtime/Robot/ARBotHW.cs) |
| 1 | [ARBot.Runtime/Robot/CameraRecoverySupervisor.cs](../Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs) |
| 1 | [ARBot.Runtime/Robot/NeoPixelBridge.cs](../Src/ARBot.Runtime/Robot/NeoPixelBridge.cs) |
| 1 | [ARBot.Runtime/SingleInstanceLock.cs](../Src/ARBot.Runtime/SingleInstanceLock.cs) |
| 2 | [ARBot.Runtime/Web/HttpMini.cs](../Src/ARBot.Runtime/Web/HttpMini.cs) |
| 1 | [ARBot.Runtime/Web/WebPreviewServer.cs](../Src/ARBot.Runtime/Web/WebPreviewServer.cs) |
| 1 | [ARBot.Runtime/Web/WebStatus.cs](../Src/ARBot.Runtime/Web/WebStatus.cs) |

</details>

## Vadné XML komentáře (0)

Žádné.


## Dlouhé metody bez komentáře (tělo ≥ 40 řádků, bez testů)

Celkem 27, z toho 9 bez komentáře i v hlavičce. Seřazeno podle délky:

| řádků | metoda | hlavička | soubor |
|---:|---|---|---|
| 235 | `Program.Usage` | — | [ARBot.Analyze/Program.cs](../Src/ARBot.Analyze/Program.cs#L435) |
| 113 | `OkluzeReport.Tisk` | — | [ARBot.Analyze/OkluzeReport.cs](../Src/ARBot.Analyze/OkluzeReport.cs#L524) |
| 91 | `Extensions.PathEdges3` | ano | [ARBot.Common/Logs/Extensions.cs](../Src/ARBot.Common/Logs/Extensions.cs#L648) |
| 67 | `SceneProfileControl.DrawHover` | — | [ARBot/Views/Controls/SceneProfileControl.cs](../Src/ARBot/Views/Controls/SceneProfileControl.cs#L231) |
| 62 | `DrawEngine.ClipLine` | — | [ARBot.Common/Common/DrawEngine.cs](../Src/ARBot.Common/Common/DrawEngine.cs#L44) |
| 62 | `DrawEngine.Line` | — | [ARBot.Common/Common/DrawEngine.cs](../Src/ARBot.Common/Common/DrawEngine.cs#L128) |
| 61 | `Extensions.PathEdges2` | ano | [ARBot.Common/Logs/Extensions.cs](../Src/ARBot.Common/Logs/Extensions.cs#L581) |
| 56 | `NativeComputeUnit (konstruktor)` | ano | [ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs#L799) |
| 55 | `MessageReader.Read` | ano | [ARBot.Common/Communication/MessageReader.cs](../Src/ARBot.Common/Communication/MessageReader.cs#L26) |
| 55 | `GraphNavigationMsg.FromData` | ano | [ARBot.Common/Logs/GraphNavigationMsg.cs](../Src/ARBot.Common/Logs/GraphNavigationMsg.cs#L278) |
| 52 | `HeadingReferencesReport.DriftAgainstGyro` | ano | [ARBot.Analyze/HeadingReferencesReport.cs](../Src/ARBot.Analyze/HeadingReferencesReport.cs#L466) |
| 51 | `Vn100Report.FieldVsTemperature` | ano | [ARBot.Analyze/Vn100Report.cs](../Src/ARBot.Analyze/Vn100Report.cs#L146) |
| 51 | `ScreenRecorder.StopAsync` | ano | [ARBot/Diagnostics/ScreenRecorder.cs](../Src/ARBot/Diagnostics/ScreenRecorder.cs#L299) |
| 50 | `AssocDump.Build` | — | [ARBot.Analyze/FusionReplayReport.cs](../Src/ARBot.Analyze/FusionReplayReport.cs#L635) |
| 48 | `CorridorStdReport.Blok4Pricne` | — | [ARBot.Analyze/CorridorStdReport.cs](../Src/ARBot.Analyze/CorridorStdReport.cs#L189) |
| 47 | `BackProjectCompare.Run` | ano | [ARBot.Analyze/BackProjectCompare.cs](../Src/ARBot.Analyze/BackProjectCompare.cs#L40) |
| 47 | `CameraProjection.UnDistort` | ano | [ARBot.Common/Coordinates/CameraProjection.cs](../Src/ARBot.Common/Coordinates/CameraProjection.cs#L206) |
| 45 | `PerfReport.Run` | ano | [ARBot.Analyze/PerfReport.cs](../Src/ARBot.Analyze/PerfReport.cs#L46) |
| 44 | `MissionState.ToLogMessage` | ano | [ARBot.Common/Missions/MissionState.cs](../Src/ARBot.Common/Missions/MissionState.cs#L97) |
| 43 | `ZasekReport.Dijkstra` | ano | [ARBot.Analyze/ZasekReport.cs](../Src/ARBot.Analyze/ZasekReport.cs#L769) |
| 43 | `MessageIndex.TryReadHeader` | ano | [ARBot.Common/Communication/MessageIndex.cs](../Src/ARBot.Common/Communication/MessageIndex.cs#L345) |
| 43 | `IMUState.QuaternionFromRotationMatrix` | — | [ARBot.Common/Models/IMUState.cs](../Src/ARBot.Common/Models/IMUState.cs#L313) |
| 43 | `JbdProtocol.TryParseBasic` | ano | [ARBot.HAL/Devices/Bms/JbdProtocol.cs](../Src/ARBot.HAL/Devices/Bms/JbdProtocol.cs#L129) |
| 42 | `CorrectionsReport.Run` | — | [ARBot.Analyze/CorrectionsReport.cs](../Src/ARBot.Analyze/CorrectionsReport.cs#L36) |
| 41 | `SyntheticFrameRenderer.RenderDepth` | ano | [ARBot.Common/Vision/Synthetic/SyntheticFrameRenderer.cs](../Src/ARBot.Common/Vision/Synthetic/SyntheticFrameRenderer.cs#L53) |
| 40 | `FusionReplayReport.RunPredstih` | ano | [ARBot.Analyze/FusionReplayReport.cs](../Src/ARBot.Analyze/FusionReplayReport.cs#L1552) |
| 40 | `TrapezoidMotionProfile.Compute` | ano | [ARBot.Common/Regulators/TrapezoidMotionProfile.cs](../Src/ARBot.Common/Regulators/TrapezoidMotionProfile.cs#L94) |

## Typy bez odkazu z jiného místa (0, kandidáti na mrtvý kód)

Typ nejvyšší úrovně, na který mimo jeho vlastní deklaraci nevede žádný identifikátor v `Src/` ani zmínka
v `.axaml`. Reflexi a použití z jiného repozitáře to nevidí, takže **ověřit ručně**; o vyřazení rozhoduje autor.


## Jazyk komentářů

Řádky komentářů včetně `///`. „Anglicky“ je odhad podle typických slov, slouží jen k nalezení souborů.

| projekt | řádků komentářů | s diakritikou | anglicky (odhad) |
|---|---:|---:|---:|
| ARBot.Common | 17 494 | 6,0 % | 2,6 % |
| ARBot.HAL | 2 173 | 15,5 % | 6,5 % |
| ARBot.HALArmbian | 693 | 10,7 % | 4,3 % |
| ARBot.HALWindows | 421 | 1,4 % | 4,8 % |
| ARBot.Runtime | 2 650 | 8,5 % | 1,4 % |
| ARBot | 3 468 | 22,3 % | 0,9 % |
| ARBot.Analyze | 4 519 | 12,9 % | 1,2 % |
| ARBot.Headless | 87 | 10,3 % | 0,0 % |
| ARBot.Record | 13 | 7,7 % | 0,0 % |
| ARBot.Common.Tests | 6 613 | 13,8 % | 1,7 % |
| ARBot.HAL.Tests | 673 | 16,0 % | 1,5 % |
| ARBot.Runtime.Tests | 429 | 18,2 % | 0,9 % |
| **celkem** | 39 233 | 10,6 % | 2,3 % |

Nejvíc anglických řádků (mimo testy):

- [ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs) (61)
- [ARBot.Common/Algorithms/ML/RANSAC.cs](../Src/ARBot.Common/Algorithms/ML/RANSAC.cs) (58)
- [ARBot.Common/Logs/Extensions.cs](../Src/ARBot.Common/Logs/Extensions.cs) (45)
- [ARBot.Common/Common/Image.cs](../Src/ARBot.Common/Common/Image.cs) (37)
- [ARBot.Common/Common/Conversions.cs](../Src/ARBot.Common/Common/Conversions.cs) (26)
- [ARBot.HAL/Devices/MotorDriver/MD23.cs](../Src/ARBot.HAL/Devices/MotorDriver/MD23.cs) (19)
- [ARBot.Common/Common/Point2D.cs](../Src/ARBot.Common/Common/Point2D.cs) (18)
- [ARBot.HAL/Devices/Uart/Uart.cs](../Src/ARBot.HAL/Devices/Uart/Uart.cs) (15)
- [ARBot.Common/Common/Line2D.cs](../Src/ARBot.Common/Common/Line2D.cs) (14)
- [ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs) (13)
- [ARBot.Runtime/Robot/ARBotRuntime.cs](../Src/ARBot.Runtime/Robot/ARBotRuntime.cs) (13)
- [ARBot.Common/Coordinates/CameraProjection.cs](../Src/ARBot.Common/Coordinates/CameraProjection.cs) (11)
- [ARBot.HAL/IUart.cs](../Src/ARBot.HAL/IUart.cs) (11)
- [ARBot.HALArmbian/Properties/AssemblyInfo.cs](../Src/ARBot.HALArmbian/Properties/AssemblyInfo.cs) (10)
- [ARBot.HALWindows/Properties/AssemblyInfo.cs](../Src/ARBot.HALWindows/Properties/AssemblyInfo.cs) (10)
