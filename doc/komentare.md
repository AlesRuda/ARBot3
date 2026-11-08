# Komentáře v kódu — stav (generováno)

> Generuje `dotnet run tools/komentare.cs`: audit build (`-p:ArbotDocAudit=true`, x64) dá varování
> kompilátoru k XML dokumentaci, zbytek je rozbor zdrojáků Roslynem. **Neupravovat ručně.**
> Plán a pravidla: [plan-komentare-kodu.md](plan-komentare-kodu.md). `ThirdParty/`, `bin/` a `obj/`
> se neměří. CS1591 = veřejný typ nebo člen bez XML dokumentace; vadné = CS1570–CS1574, CS1587 a další
> (komentář, který neodpovídá kódu).

## Souhrn po projektech

| skupina | projekt | souborů | řádků kódu | `///` na 100 ř. kódu | CS1591 | vadné XML | metody ≥ 40 ř. bez komentáře |
|---|---|---:|---:|---:|---:|---:|---:|
| knihovny | ARBot.Common | 291 | 34 010 | 41,7 | 1 116 | 122 | 16 |
| knihovny | ARBot.HAL | 65 | 5 678 | 34,7 | 292 | 19 | 2 |
| knihovny | ARBot.HALArmbian | 7 | 1 027 | 54,5 | 3 | 1 | 0 |
| knihovny | ARBot.HALWindows | 7 | 1 018 | 32,0 | 18 | 0 | 0 |
| knihovny | ARBot.Runtime | 18 | 4 735 | 39,4 | 28 | 16 | 0 |
| **knihovny celkem** |  | 388 | 46 468 | 40,7 | 1 457 | 158 | 18 |
| aplikace a nástroje | ARBot | 78 | 10 933 | 21,3 | 221 | 23 | 2 |
| aplikace a nástroje | ARBot.Analyze | 58 | 21 574 | 13,7 | 75 | 43 | 11 |
| aplikace a nástroje | ARBot.Headless | 1 | 210 | 12,9 | 0 | 0 | 0 |
| aplikace a nástroje | ARBot.Record | 1 | 101 | 8,9 | 0 | 0 | 0 |
| **aplikace a nástroje celkem** |  | 138 | 32 818 | 16,2 | 296 | 66 | 13 |
| testy | ARBot.Common.Tests | 212 | 30 562 | 13,9 | 1 339 | 8 | 7 |
| testy | ARBot.HAL.Tests | 30 | 3 172 | 14,2 | 135 | 0 | 0 |
| testy | ARBot.Runtime.Tests | 17 | 2 428 | 12,9 | 138 | 0 | 0 |
| **testy celkem** |  | 259 | 36 162 | 13,9 | 1 612 | 8 | 7 |
| **celkem** |  | 785 | 115 448 | 25,3 | 3 365 | 232 | 38 |

## Nejvíc chybějící XML dokumentace (CS1591, bez testů)

| CS1591 | soubor |
|---:|---|
| 115 | [ARBot.Common/Configuration/ParamRegistry.cs](../Src/ARBot.Common/Configuration/ParamRegistry.cs) |
| 104 | [ARBot.Common/Common/clipper.cs](../Src/ARBot.Common/Common/clipper.cs) |
| 85 | [ARBot.HAL/Devices/Spi/FTDISpi.cs](../Src/ARBot.HAL/Devices/Spi/FTDISpi.cs) |
| 59 | [ARBot.Common/Fusion/Measurements.cs](../Src/ARBot.Common/Fusion/Measurements.cs) |
| 57 | [ARBot.HAL/Devices/Gimbal/Storm32.cs](../Src/ARBot.HAL/Devices/Gimbal/Storm32.cs) |
| 51 | [ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs) |
| 46 | [ARBot.Common/Logs/Message.cs](../Src/ARBot.Common/Logs/Message.cs) |
| 23 | [ARBot.Common/Logs/PerfMsg.cs](../Src/ARBot.Common/Logs/PerfMsg.cs) |
| 21 | [ARBot.Common/Missions/MissionState.cs](../Src/ARBot.Common/Missions/MissionState.cs) |
| 21 | [ARBot.HAL/RegisterFile.cs](../Src/ARBot.HAL/RegisterFile.cs) |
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

## Vadné XML komentáře (232)

- [ARBot.Analyze/BackProjectReportTruth.cs](../Src/ARBot.Analyze/BackProjectReportTruth.cs)
  - [ř. 48](../Src/ARBot.Analyze/BackProjectReportTruth.cs#L48) CS1573: Parameter 'resizeCenter' has no matching param tag in the XML comment for 'BackProjectReport.Truth(string, string, bool, string, byte, bool)' (but other parameters do)
- [ARBot.Analyze/BatteryReport.cs](../Src/ARBot.Analyze/BatteryReport.cs)
  - [ř. 30](../Src/ARBot.Analyze/BatteryReport.cs#L30) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'BatteryReport.Run(RecordFile, double)' (but other parameters do)
- [ARBot.Analyze/BumpDepthReport.cs](../Src/ARBot.Analyze/BumpDepthReport.cs)
  - [ř. 51](../Src/ARBot.Analyze/BumpDepthReport.cs#L51) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'BumpDepthReport.Run(RecordFile, List<(double T, double S)>, Func<double, double>, double, double, double, double, int)' (but other parameters do)
  - [ř. 52](../Src/ARBot.Analyze/BumpDepthReport.cs#L52) CS1573: Parameter 'odS' has no matching param tag in the XML comment for 'BumpDepthReport.Run(RecordFile, List<(double T, double S)>, Func<double, double>, double, double, double, double, int)' (but other parameters do)
  - [ř. 52](../Src/ARBot.Analyze/BumpDepthReport.cs#L52) CS1573: Parameter 'doS' has no matching param tag in the XML comment for 'BumpDepthReport.Run(RecordFile, List<(double T, double S)>, Func<double, double>, double, double, double, double, int)' (but other parameters do)
  - [ř. 53](../Src/ARBot.Analyze/BumpDepthReport.cs#L53) CS1573: Parameter 'maxFrames' has no matching param tag in the XML comment for 'BumpDepthReport.Run(RecordFile, List<(double T, double S)>, Func<double, double>, double, double, double, double, int)' (but other parameters do)
- [ARBot.Analyze/BumpReport.cs](../Src/ARBot.Analyze/BumpReport.cs)
  - [ř. 103](../Src/ARBot.Analyze/BumpReport.cs#L103) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'BumpReport.Run(RecordFile, double, double, double, double, double, double, double, int, double, string, string, int, double, double, int)' (but other parameters do)
  - [ř. 780](../Src/ARBot.Analyze/BumpReport.cs#L780) CS1573: Parameter 's' has no matching param tag in the XML comment for 'BumpReport.Profil(List<BumpReport.Sample>, List<BumpReport.Spike>, double, double, int, out double, out double)' (but other parameters do)
  - [ř. 780](../Src/ARBot.Analyze/BumpReport.cs#L780) CS1573: Parameter 'silne' has no matching param tag in the XML comment for 'BumpReport.Profil(List<BumpReport.Sample>, List<BumpReport.Spike>, double, double, int, out double, out double)' (but other parameters do)
  - [ř. 780](../Src/ARBot.Analyze/BumpReport.cs#L780) CS1573: Parameter 'krok' has no matching param tag in the XML comment for 'BumpReport.Profil(List<BumpReport.Sample>, List<BumpReport.Spike>, double, double, int, out double, out double)' (but other parameters do)
  - [ř. 780](../Src/ARBot.Analyze/BumpReport.cs#L780) CS1573: Parameter 'maxLag' has no matching param tag in the XML comment for 'BumpReport.Profil(List<BumpReport.Sample>, List<BumpReport.Spike>, double, double, int, out double, out double)' (but other parameters do)
  - [ř. 781](../Src/ARBot.Analyze/BumpReport.cs#L781) CS1573: Parameter 'peak' has no matching param tag in the XML comment for 'BumpReport.Profil(List<BumpReport.Sample>, List<BumpReport.Spike>, double, double, int, out double, out double)' (but other parameters do)
  - [ř. 781](../Src/ARBot.Analyze/BumpReport.cs#L781) CS1573: Parameter 'maxv' has no matching param tag in the XML comment for 'BumpReport.Profil(List<BumpReport.Sample>, List<BumpReport.Spike>, double, double, int, out double, out double)' (but other parameters do)
- [ARBot.Analyze/CameraFramesReport.cs](../Src/ARBot.Analyze/CameraFramesReport.cs)
  - [ř. 35](../Src/ARBot.Analyze/CameraFramesReport.cs#L35) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'CameraFramesReport.Run(RecordFile, int, int, string)' (but other parameters do)
  - [ř. 35](../Src/ARBot.Analyze/CameraFramesReport.cs#L35) CS1573: Parameter 'limit' has no matching param tag in the XML comment for 'CameraFramesReport.Run(RecordFile, int, int, string)' (but other parameters do)
- [ARBot.Analyze/EnvelopeReport.cs](../Src/ARBot.Analyze/EnvelopeReport.cs)
  - [ř. 58](../Src/ARBot.Analyze/EnvelopeReport.cs#L58) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'EnvelopeReport.Run(RecordFile, double, double, double, double)' (but other parameters do)
- [ARBot.Analyze/FreeRunReport.cs](../Src/ARBot.Analyze/FreeRunReport.cs)
  - [ř. 29](../Src/ARBot.Analyze/FreeRunReport.cs#L29) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'FreeRunReport.Run(RecordFile, double, double)' (but other parameters do)
- [ARBot.Analyze/GpsReport.cs](../Src/ARBot.Analyze/GpsReport.cs)
  - [ř. 55](../Src/ARBot.Analyze/GpsReport.cs#L55) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'GpsReport.Run(RecordFile, double, double, int, double, double, double, double, string, bool, bool)' (but other parameters do)
  - [ř. 55](../Src/ARBot.Analyze/GpsReport.cs#L55) CS1573: Parameter 'minStandS' has no matching param tag in the XML comment for 'GpsReport.Run(RecordFile, double, double, int, double, double, double, double, string, bool, bool)' (but other parameters do)
  - [ř. 55](../Src/ARBot.Analyze/GpsReport.cs#L55) CS1573: Parameter 'gpsMaxDop' has no matching param tag in the XML comment for 'GpsReport.Run(RecordFile, double, double, int, double, double, double, double, string, bool, bool)' (but other parameters do)
  - [ř. 55](../Src/ARBot.Analyze/GpsReport.cs#L55) CS1573: Parameter 'gpsMinSat' has no matching param tag in the XML comment for 'GpsReport.Run(RecordFile, double, double, int, double, double, double, double, string, bool, bool)' (but other parameters do)
  - [ř. 56](../Src/ARBot.Analyze/GpsReport.cs#L56) CS1573: Parameter 'standTolM' has no matching param tag in the XML comment for 'GpsReport.Run(RecordFile, double, double, int, double, double, double, double, string, bool, bool)' (but other parameters do)
  - [ř. 56](../Src/ARBot.Analyze/GpsReport.cs#L56) CS1573: Parameter 'minJizdaS' has no matching param tag in the XML comment for 'GpsReport.Run(RecordFile, double, double, int, double, double, double, double, string, bool, bool)' (but other parameters do)
  - [ř. 56](../Src/ARBot.Analyze/GpsReport.cs#L56) CS1573: Parameter 'minDrahaM' has no matching param tag in the XML comment for 'GpsReport.Run(RecordFile, double, double, int, double, double, double, double, string, bool, bool)' (but other parameters do)
  - [ř. 1872](../Src/ARBot.Analyze/GpsReport.cs#L1872) CS1574: XML comment has cref attribute 'StandTolM' that could not be resolved
- [ARBot.Analyze/HeadingReferencesReport.cs](../Src/ARBot.Analyze/HeadingReferencesReport.cs)
  - [ř. 42](../Src/ARBot.Analyze/HeadingReferencesReport.cs#L42) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'HeadingReferencesReport.Run(RecordFile, bool, string, double)' (but other parameters do)
  - [ř. 42](../Src/ARBot.Analyze/HeadingReferencesReport.cs#L42) CS1573: Parameter 'csvPath' has no matching param tag in the XML comment for 'HeadingReferencesReport.Run(RecordFile, bool, string, double)' (but other parameters do)
  - [ř. 43](../Src/ARBot.Analyze/HeadingReferencesReport.cs#L43) CS1573: Parameter 'binSec' has no matching param tag in the XML comment for 'HeadingReferencesReport.Run(RecordFile, bool, string, double)' (but other parameters do)
- [ARBot.Analyze/HoldReport.cs](../Src/ARBot.Analyze/HoldReport.cs)
  - [ř. 38](../Src/ARBot.Analyze/HoldReport.cs#L38) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'HoldReport.Run(RecordFile, double, double, bool)' (but other parameters do)
  - [ř. 38](../Src/ARBot.Analyze/HoldReport.cs#L38) CS1573: Parameter 'beforeSec' has no matching param tag in the XML comment for 'HoldReport.Run(RecordFile, double, double, bool)' (but other parameters do)
  - [ř. 38](../Src/ARBot.Analyze/HoldReport.cs#L38) CS1573: Parameter 'afterSec' has no matching param tag in the XML comment for 'HoldReport.Run(RecordFile, double, double, bool)' (but other parameters do)
- [ARBot.Analyze/LocalPlanReport.cs](../Src/ARBot.Analyze/LocalPlanReport.cs)
  - [ř. 41](../Src/ARBot.Analyze/LocalPlanReport.cs#L41) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'LocalPlanReport.Run(RecordFile, double, double, double, double)' (but other parameters do)
  - [ř. 41](../Src/ARBot.Analyze/LocalPlanReport.cs#L41) CS1573: Parameter 'detailFrom' has no matching param tag in the XML comment for 'LocalPlanReport.Run(RecordFile, double, double, double, double)' (but other parameters do)
  - [ř. 41](../Src/ARBot.Analyze/LocalPlanReport.cs#L41) CS1573: Parameter 'detailTo' has no matching param tag in the XML comment for 'LocalPlanReport.Run(RecordFile, double, double, double, double)' (but other parameters do)
- [ARBot.Analyze/LogReport.cs](../Src/ARBot.Analyze/LogReport.cs)
  - [ř. 26](../Src/ARBot.Analyze/LogReport.cs#L26) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'LogReport.Run(RecordFile, string, int)' (but other parameters do)
- [ARBot.Analyze/MissionReport.cs](../Src/ARBot.Analyze/MissionReport.cs)
  - [ř. 35](../Src/ARBot.Analyze/MissionReport.cs#L35) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'MissionReport.Run(RecordFile, string, string, int)' (but other parameters do)
- [ARBot.Analyze/PerfReport.cs](../Src/ARBot.Analyze/PerfReport.cs)
  - [ř. 45](../Src/ARBot.Analyze/PerfReport.cs#L45) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'PerfReport.Run(RecordFile, string, string, int, double)' (but other parameters do)
- [ARBot.Analyze/SigmaReport.cs](../Src/ARBot.Analyze/SigmaReport.cs)
  - [ř. 33](../Src/ARBot.Analyze/SigmaReport.cs#L33) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'SigmaReport.Run(RecordFile, double, double, double)' (but other parameters do)
  - [ř. 33](../Src/ARBot.Analyze/SigmaReport.cs#L33) CS1573: Parameter 'trueDx' has no matching param tag in the XML comment for 'SigmaReport.Run(RecordFile, double, double, double)' (but other parameters do)
  - [ř. 33](../Src/ARBot.Analyze/SigmaReport.cs#L33) CS1573: Parameter 'trueDy' has no matching param tag in the XML comment for 'SigmaReport.Run(RecordFile, double, double, double)' (but other parameters do)
- [ARBot.Analyze/WedgeReport.cs](../Src/ARBot.Analyze/WedgeReport.cs)
  - [ř. 57](../Src/ARBot.Analyze/WedgeReport.cs#L57) CS1573: Parameter 'rec' has no matching param tag in the XML comment for 'WedgeReport.Run(RecordFile, int, double, double, double)' (but other parameters do)
  - [ř. 57](../Src/ARBot.Analyze/WedgeReport.cs#L57) CS1573: Parameter 'limit' has no matching param tag in the XML comment for 'WedgeReport.Run(RecordFile, int, double, double, double)' (but other parameters do)
  - [ř. 57](../Src/ARBot.Analyze/WedgeReport.cs#L57) CS1573: Parameter 'wedgeConf' has no matching param tag in the XML comment for 'WedgeReport.Run(RecordFile, int, double, double, double)' (but other parameters do)
- [ARBot.Common.Tests/Localization/CorrelationTestScenes.cs](../Src/ARBot.Common.Tests/Localization/CorrelationTestScenes.cs)
  - [ř. 128](../Src/ARBot.Common.Tests/Localization/CorrelationTestScenes.cs#L128) CS1573: Parameter 'scene' has no matching param tag in the XML comment for 'CorrelationTestScenes.GridFromScene(RoadScene, double, double, double, double, double, int, double)' (but other parameters do)
  - [ř. 128](../Src/ARBot.Common.Tests/Localization/CorrelationTestScenes.cs#L128) CS1573: Parameter 'robotX' has no matching param tag in the XML comment for 'CorrelationTestScenes.GridFromScene(RoadScene, double, double, double, double, double, int, double)' (but other parameters do)
  - [ř. 128](../Src/ARBot.Common.Tests/Localization/CorrelationTestScenes.cs#L128) CS1573: Parameter 'robotY' has no matching param tag in the XML comment for 'CorrelationTestScenes.GridFromScene(RoadScene, double, double, double, double, double, int, double)' (but other parameters do)
  - [ř. 129](../Src/ARBot.Common.Tests/Localization/CorrelationTestScenes.cs#L129) CS1573: Parameter 'dx0' has no matching param tag in the XML comment for 'CorrelationTestScenes.GridFromScene(RoadScene, double, double, double, double, double, int, double)' (but other parameters do)
  - [ř. 129](../Src/ARBot.Common.Tests/Localization/CorrelationTestScenes.cs#L129) CS1573: Parameter 'dy0' has no matching param tag in the XML comment for 'CorrelationTestScenes.GridFromScene(RoadScene, double, double, double, double, double, int, double)' (but other parameters do)
  - [ř. 129](../Src/ARBot.Common.Tests/Localization/CorrelationTestScenes.cs#L129) CS1573: Parameter 'phi0' has no matching param tag in the XML comment for 'CorrelationTestScenes.GridFromScene(RoadScene, double, double, double, double, double, int, double)' (but other parameters do)
- [ARBot.Common.Tests/Runtime/FileSourceSeekTests.cs](../Src/ARBot.Common.Tests/Runtime/FileSourceSeekTests.cs)
  - [ř. 14](../Src/ARBot.Common.Tests/Runtime/FileSourceSeekTests.cs#L14) CS1570: XML comment has badly formed XML -- 'Reference to undefined entity 'le'.'
- [ARBot.Common.Tests/Vision/Synthetic/SyntheticSceneTraversabilityTests.cs](../Src/ARBot.Common.Tests/Vision/Synthetic/SyntheticSceneTraversabilityTests.cs)
  - [ř. 81](../Src/ARBot.Common.Tests/Vision/Synthetic/SyntheticSceneTraversabilityTests.cs#L81) CS1574: XML comment has cref attribute 'Profile' that could not be resolved
- [ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs)
  - [ř. 121](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs#L121) CS1572: XML comment has a param tag for 'uais', but there is no parameter by that name
  - [ř. 124](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs#L124) CS1573: Parameter 'ais' has no matching param tag in the XML comment for 'NativeComputeUnit.NativeMethods.ClearAggregateImpl(AggregateItem[], int[], int)' (but other parameters do)
  - [ř. 124](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs#L124) CS1573: Parameter 'uias' has no matching param tag in the XML comment for 'NativeComputeUnit.NativeMethods.ClearAggregateImpl(AggregateItem[], int[], int)' (but other parameters do)
  - [ř. 179](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs#L179) CS1572: XML comment has a param tag for 'ptr', but there is no parameter by that name
  - [ř. 181](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs#L181) CS1573: Parameter 'pars' has no matching param tag in the XML comment for 'NativeComputeUnit.NativeMethods.ResetPlaneParams(ref PlaneParams)' (but other parameters do)
- [ARBot.Common/Algorithms/ML/RANSAC.cs](../Src/ARBot.Common/Algorithms/ML/RANSAC.cs)
  - [ř. 321](../Src/ARBot.Common/Algorithms/ML/RANSAC.cs#L321) CS1573: Parameter 'seed' has no matching param tag in the XML comment for 'RANSAC.LinearRegresion(List<Point2D>, int, double, double, int?)' (but other parameters do)
  - [ř. 350](../Src/ARBot.Common/Algorithms/ML/RANSAC.cs#L350) CS1573: Parameter 'seed' has no matching param tag in the XML comment for 'RANSAC.LinearRegresion2<T>(List<T>, int, double, double, Func<T, Point2D>, Action<T>, int?)' (but other parameters do)
  - [ř. 399](../Src/ARBot.Common/Algorithms/ML/RANSAC.cs#L399) CS1573: Parameter 'seed' has no matching param tag in the XML comment for 'RANSAC.LinearRegresion<T>(List<T>, int, Func<Point2D, double>, double, Func<T, Point2D>, Action<T>, int?)' (but other parameters do)
  - [ř. 440](../Src/ARBot.Common/Algorithms/ML/RANSAC.cs#L440) CS1573: Parameter 'seed' has no matching param tag in the XML comment for 'RANSAC.LinearRegresion<T>(List<T>, int, double, double, Func<T, Point2D>, Action<T>, int?)' (but other parameters do)
- [ARBot.Common/Calibration/MagCalFit.cs](../Src/ARBot.Common/Calibration/MagCalFit.cs)
  - [ř. 113](../Src/ARBot.Common/Calibration/MagCalFit.cs#L113) CS1573: Parameter 'mag' has no matching param tag in the XML comment for 'MagCalFit.TryFit(IReadOnlyList<Vector3>, double, out MagCalResult, out double, out string, IReadOnlyList<Vector3>, double)' (but other parameters do)
  - [ř. 113](../Src/ARBot.Common/Calibration/MagCalFit.cs#L113) CS1573: Parameter 'bRefG' has no matching param tag in the XML comment for 'MagCalFit.TryFit(IReadOnlyList<Vector3>, double, out MagCalResult, out double, out string, IReadOnlyList<Vector3>, double)' (but other parameters do)
  - [ř. 114](../Src/ARBot.Common/Calibration/MagCalFit.cs#L114) CS1573: Parameter 'result' has no matching param tag in the XML comment for 'MagCalFit.TryFit(IReadOnlyList<Vector3>, double, out MagCalResult, out double, out string, IReadOnlyList<Vector3>, double)' (but other parameters do)
  - [ř. 114](../Src/ARBot.Common/Calibration/MagCalFit.cs#L114) CS1573: Parameter 'condition' has no matching param tag in the XML comment for 'MagCalFit.TryFit(IReadOnlyList<Vector3>, double, out MagCalResult, out double, out string, IReadOnlyList<Vector3>, double)' (but other parameters do)
  - [ř. 115](../Src/ARBot.Common/Calibration/MagCalFit.cs#L115) CS1573: Parameter 'acc' has no matching param tag in the XML comment for 'MagCalFit.TryFit(IReadOnlyList<Vector3>, double, out MagCalResult, out double, out string, IReadOnlyList<Vector3>, double)' (but other parameters do)
  - [ř. 116](../Src/ARBot.Common/Calibration/MagCalFit.cs#L116) CS1573: Parameter 'maxCondition' has no matching param tag in the XML comment for 'MagCalFit.TryFit(IReadOnlyList<Vector3>, double, out MagCalResult, out double, out string, IReadOnlyList<Vector3>, double)' (but other parameters do)
- [ARBot.Common/Common/BGR32.cs](../Src/ARBot.Common/Common/BGR32.cs)
  - [ř. 129](../Src/ARBot.Common/Common/BGR32.cs#L129) CS1587: XML comment is not placed on a valid language element
- [ARBot.Common/Common/Conversions.cs](../Src/ARBot.Common/Common/Conversions.cs)
  - [ř. 16](../Src/ARBot.Common/Common/Conversions.cs#L16) CS1572: XML comment has a param tag for 'azimut', but there is no parameter by that name
  - [ř. 18](../Src/ARBot.Common/Common/Conversions.cs#L18) CS1573: Parameter 'deg' has no matching param tag in the XML comment for 'Conversions.Deg2Rad(double)' (but other parameters do)
  - [ř. 26](../Src/ARBot.Common/Common/Conversions.cs#L26) CS1572: XML comment has a param tag for 'azimut', but there is no parameter by that name
  - [ř. 28](../Src/ARBot.Common/Common/Conversions.cs#L28) CS1573: Parameter 'rad' has no matching param tag in the XML comment for 'Conversions.Rad2Deg(double)' (but other parameters do)
  - [ř. 221](../Src/ARBot.Common/Common/Conversions.cs#L221) CS1587: XML comment is not placed on a valid language element
- [ARBot.Common/Common/Gray.cs](../Src/ARBot.Common/Common/Gray.cs)
  - [ř. 107](../Src/ARBot.Common/Common/Gray.cs#L107) CS1587: XML comment is not placed on a valid language element
- [ARBot.Common/Common/Gray16.cs](../Src/ARBot.Common/Common/Gray16.cs)
  - [ř. 119](../Src/ARBot.Common/Common/Gray16.cs#L119) CS1587: XML comment is not placed on a valid language element
- [ARBot.Common/Common/Gray32.cs](../Src/ARBot.Common/Common/Gray32.cs)
  - [ř. 117](../Src/ARBot.Common/Common/Gray32.cs#L117) CS1587: XML comment is not placed on a valid language element
- [ARBot.Common/Common/IPixel.cs](../Src/ARBot.Common/Common/IPixel.cs)
  - [ř. 19](../Src/ARBot.Common/Common/IPixel.cs#L19) CS1587: XML comment is not placed on a valid language element
- [ARBot.Common/Common/Image.cs](../Src/ARBot.Common/Common/Image.cs)
  - [ř. 260](../Src/ARBot.Common/Common/Image.cs#L260) CS1711: XML comment has a typeparam tag for 'TDest', but there is no type parameter by that name
  - [ř. 283](../Src/ARBot.Common/Common/Image.cs#L283) CS1711: XML comment has a typeparam tag for 'TDest', but there is no type parameter by that name
  - [ř. 286](../Src/ARBot.Common/Common/Image.cs#L286) CS1573: Parameter 'x1' has no matching param tag in the XML comment for 'Image<T>.ForEach(int, int, int, int, Action<int, int, T>)' (but other parameters do)
  - [ř. 286](../Src/ARBot.Common/Common/Image.cs#L286) CS1573: Parameter 'y1' has no matching param tag in the XML comment for 'Image<T>.ForEach(int, int, int, int, Action<int, int, T>)' (but other parameters do)
  - [ř. 286](../Src/ARBot.Common/Common/Image.cs#L286) CS1573: Parameter 'x2' has no matching param tag in the XML comment for 'Image<T>.ForEach(int, int, int, int, Action<int, int, T>)' (but other parameters do)
  - [ř. 286](../Src/ARBot.Common/Common/Image.cs#L286) CS1573: Parameter 'y2' has no matching param tag in the XML comment for 'Image<T>.ForEach(int, int, int, int, Action<int, int, T>)' (but other parameters do)
  - [ř. 369](../Src/ARBot.Common/Common/Image.cs#L369) CS1587: XML comment is not placed on a valid language element
  - [ř. 492](../Src/ARBot.Common/Common/Image.cs#L492) CS1573: Parameter 'r' has no matching param tag in the XML comment for 'Image<T>.Hrany(Image<Gray32>, int)' (but other parameters do)
- [ARBot.Common/Common/LineFit.cs](../Src/ARBot.Common/Common/LineFit.cs)
  - [ř. 123](../Src/ARBot.Common/Common/LineFit.cs#L123) CS1573: Parameter 'points' has no matching param tag in the XML comment for 'LineFit.Orthogonal(IReadOnlyList<Point2D>, double[])' (but other parameters do)
  - [ř. 161](../Src/ARBot.Common/Common/LineFit.cs#L161) CS1573: Parameter 'points' has no matching param tag in the XML comment for 'LineFit.Irls(IReadOnlyList<Point2D>, Func<Point2D, double>, double, int, LineFit.Weight, Line2D)' (but other parameters do)
  - [ř. 161](../Src/ARBot.Common/Common/LineFit.cs#L161) CS1573: Parameter 'tolerance' has no matching param tag in the XML comment for 'LineFit.Irls(IReadOnlyList<Point2D>, Func<Point2D, double>, double, int, LineFit.Weight, Line2D)' (but other parameters do)
  - [ř. 162](../Src/ARBot.Common/Common/LineFit.cs#L162) CS1573: Parameter 'k' has no matching param tag in the XML comment for 'LineFit.Irls(IReadOnlyList<Point2D>, Func<Point2D, double>, double, int, LineFit.Weight, Line2D)' (but other parameters do)
  - [ř. 162](../Src/ARBot.Common/Common/LineFit.cs#L162) CS1573: Parameter 'iterations' has no matching param tag in the XML comment for 'LineFit.Irls(IReadOnlyList<Point2D>, Func<Point2D, double>, double, int, LineFit.Weight, Line2D)' (but other parameters do)
  - [ř. 162](../Src/ARBot.Common/Common/LineFit.cs#L162) CS1573: Parameter 'kind' has no matching param tag in the XML comment for 'LineFit.Irls(IReadOnlyList<Point2D>, Func<Point2D, double>, double, int, LineFit.Weight, Line2D)' (but other parameters do)
- [ARBot.Common/Common/Point2D.cs](../Src/ARBot.Common/Common/Point2D.cs)
  - [ř. 212](../Src/ARBot.Common/Common/Point2D.cs#L212) CS1572: XML comment has a param tag for 'polys', but there is no parameter by that name
  - [ř. 214](../Src/ARBot.Common/Common/Point2D.cs#L214) CS1573: Parameter 'left' has no matching param tag in the XML comment for 'Point2D.PolyUnion(List<Point2D>, List<Point2D>)' (but other parameters do)
  - [ř. 214](../Src/ARBot.Common/Common/Point2D.cs#L214) CS1573: Parameter 'right' has no matching param tag in the XML comment for 'Point2D.PolyUnion(List<Point2D>, List<Point2D>)' (but other parameters do)
- [ARBot.Common/Common/RGB.cs](../Src/ARBot.Common/Common/RGB.cs)
  - [ř. 127](../Src/ARBot.Common/Common/RGB.cs#L127) CS1587: XML comment is not placed on a valid language element
- [ARBot.Common/Communication/FileMessageSource.cs](../Src/ARBot.Common/Communication/FileMessageSource.cs)
  - [ř. 22](../Src/ARBot.Common/Communication/FileMessageSource.cs#L22) CS1570: XML comment has badly formed XML -- 'Reference to undefined entity 'le'.'
  - [ř. 209](../Src/ARBot.Common/Communication/FileMessageSource.cs#L209) CS1570: XML comment has badly formed XML -- 'Reference to undefined entity 'le'.'
- [ARBot.Common/Communication/MessageCatalog.cs](../Src/ARBot.Common/Communication/MessageCatalog.cs)
  - [ř. 11](../Src/ARBot.Common/Communication/MessageCatalog.cs#L11) CS1574: XML comment has cref attribute 'MessageQueue' that could not be resolved
- [ARBot.Common/Communication/MessageIndex.cs](../Src/ARBot.Common/Communication/MessageIndex.cs)
  - [ř. 150](../Src/ARBot.Common/Communication/MessageIndex.cs#L150) CS1573: Parameter 's' has no matching param tag in the XML comment for 'MessageIndex.Read(Stream, Encoding, out bool)' (but other parameters do)
  - [ř. 150](../Src/ARBot.Common/Communication/MessageIndex.cs#L150) CS1573: Parameter 'encoding' has no matching param tag in the XML comment for 'MessageIndex.Read(Stream, Encoding, out bool)' (but other parameters do)
  - [ř. 395](../Src/ARBot.Common/Communication/MessageIndex.cs#L395) CS1573: Parameter 'recPath' has no matching param tag in the XML comment for 'MessageIndex.LoadFile(string, Encoding, IReadOnlyDictionary<string, Message>, bool, out IndexLoadReport)' (but other parameters do)
  - [ř. 395](../Src/ARBot.Common/Communication/MessageIndex.cs#L395) CS1573: Parameter 'encoding' has no matching param tag in the XML comment for 'MessageIndex.LoadFile(string, Encoding, IReadOnlyDictionary<string, Message>, bool, out IndexLoadReport)' (but other parameters do)
  - [ř. 396](../Src/ARBot.Common/Communication/MessageIndex.cs#L396) CS1573: Parameter 'prototypes' has no matching param tag in the XML comment for 'MessageIndex.LoadFile(string, Encoding, IReadOnlyDictionary<string, Message>, bool, out IndexLoadReport)' (but other parameters do)
  - [ř. 397](../Src/ARBot.Common/Communication/MessageIndex.cs#L397) CS1573: Parameter 'report' has no matching param tag in the XML comment for 'MessageIndex.LoadFile(string, Encoding, IReadOnlyDictionary<string, Message>, bool, out IndexLoadReport)' (but other parameters do)
- [ARBot.Common/Communication/RoleRouter.cs](../Src/ARBot.Common/Communication/RoleRouter.cs)
  - [ř. 8](../Src/ARBot.Common/Communication/RoleRouter.cs#L8) CS1574: XML comment has cref attribute 'Stream' that could not be resolved
  - [ř. 10](../Src/ARBot.Common/Communication/RoleRouter.cs#L10) CS1574: XML comment has cref attribute 'Processing' that could not be resolved
  - [ř. 12](../Src/ARBot.Common/Communication/RoleRouter.cs#L12) CS1574: XML comment has cref attribute 'Stream' that could not be resolved
  - [ř. 22](../Src/ARBot.Common/Communication/RoleRouter.cs#L22) CS1570: XML comment has badly formed XML -- 'Reference to undefined entity 'cup'.'
- [ARBot.Common/Configuration/Profile.cs](../Src/ARBot.Common/Configuration/Profile.cs)
  - [ř. 208](../Src/ARBot.Common/Configuration/Profile.cs#L208) CS1587: XML comment is not placed on a valid language element
- [ARBot.Common/Coordinates/CameraProjection.cs](../Src/ARBot.Common/Coordinates/CameraProjection.cs)
  - [ř. 30](../Src/ARBot.Common/Coordinates/CameraProjection.cs#L30) CS1573: Parameter 'from' has no matching param tag in the XML comment for 'CameraProjection.CameraProjection(Intrinsics, Intrinsics, Matrix4x4, Matrix4x4)' (but other parameters do)
  - [ř. 30](../Src/ARBot.Common/Coordinates/CameraProjection.cs#L30) CS1573: Parameter 'to' has no matching param tag in the XML comment for 'CameraProjection.CameraProjection(Intrinsics, Intrinsics, Matrix4x4, Matrix4x4)' (but other parameters do)
- [ARBot.Common/Coordinates/CameraProjectionInfo.cs](../Src/ARBot.Common/Coordinates/CameraProjectionInfo.cs)
  - [ř. 118](../Src/ARBot.Common/Coordinates/CameraProjectionInfo.cs#L118) CS1573: Parameter 'br' has no matching param tag in the XML comment for 'CameraProjectionInfo.Read(BinaryReader, bool)' (but other parameters do)
- [ARBot.Common/Coordinates/ICameraProjection.cs](../Src/ARBot.Common/Coordinates/ICameraProjection.cs)
  - [ř. 124](../Src/ARBot.Common/Coordinates/ICameraProjection.cs#L124) CS1572: XML comment has a param tag for 'image', but there is no parameter by that name
  - [ř. 125](../Src/ARBot.Common/Coordinates/ICameraProjection.cs#L125) CS1573: Parameter 'depth' has no matching param tag in the XML comment for 'IDepthCameraProjection.GetPointCloud(Image<Gray16>)' (but other parameters do)
- [ARBot.Common/Coordinates/Transformation.cs](../Src/ARBot.Common/Coordinates/Transformation.cs)
  - [ř. 30](../Src/ARBot.Common/Coordinates/Transformation.cs#L30) CS1572: XML comment has a param tag for 'la', but there is no parameter by that name
  - [ř. 31](../Src/ARBot.Common/Coordinates/Transformation.cs#L31) CS1572: XML comment has a param tag for 'lo', but there is no parameter by that name
  - [ř. 33](../Src/ARBot.Common/Coordinates/Transformation.cs#L33) CS1573: Parameter 'latitude' has no matching param tag in the XML comment for 'Transformation.Transformation(double, double, bool)' (but other parameters do)
  - [ř. 33](../Src/ARBot.Common/Coordinates/Transformation.cs#L33) CS1573: Parameter 'longitude' has no matching param tag in the XML comment for 'Transformation.Transformation(double, double, bool)' (but other parameters do)
- [ARBot.Common/Devices/CameraFrame.cs](../Src/ARBot.Common/Devices/CameraFrame.cs)
  - [ř. 174](../Src/ARBot.Common/Devices/CameraFrame.cs#L174) CS1573: Parameter 'br' has no matching param tag in the XML comment for 'CameraFrame.ReadPathEdges(BinaryReader, bool)' (but other parameters do)
- [ARBot.Common/Localization/CorrelationCovariance.cs](../Src/ARBot.Common/Localization/CorrelationCovariance.cs)
  - [ř. 189](../Src/ARBot.Common/Localization/CorrelationCovariance.cs#L189) CS1570: XML comment has badly formed XML -- 'An identifier was expected.'
- [ARBot.Common/Localization/CorridorFinder.cs](../Src/ARBot.Common/Localization/CorridorFinder.cs)
  - [ř. 47](../Src/ARBot.Common/Localization/CorridorFinder.cs#L47) CS1573: Parameter 'leftPoints' has no matching param tag in the XML comment for 'CorridorFinder.Find(IReadOnlyList<Point2D>, IReadOnlyList<Point2D>, int)' (but other parameters do)
  - [ř. 47](../Src/ARBot.Common/Localization/CorridorFinder.cs#L47) CS1573: Parameter 'rightPoints' has no matching param tag in the XML comment for 'CorridorFinder.Find(IReadOnlyList<Point2D>, IReadOnlyList<Point2D>, int)' (but other parameters do)
- [ARBot.Common/Localization/CorridorLocalizer.cs](../Src/ARBot.Common/Localization/CorridorLocalizer.cs)
  - [ř. 109](../Src/ARBot.Common/Localization/CorridorLocalizer.cs#L109) CS1573: Parameter 'engine' has no matching param tag in the XML comment for 'CorridorLocalizer.CorridorLocalizer(AsyncFusionEngine, RoadNetwork, GeoReference, CorridorLocalizerConfig, int)' (but other parameters do)
  - [ř. 109](../Src/ARBot.Common/Localization/CorridorLocalizer.cs#L109) CS1573: Parameter 'network' has no matching param tag in the XML comment for 'CorridorLocalizer.CorridorLocalizer(AsyncFusionEngine, RoadNetwork, GeoReference, CorridorLocalizerConfig, int)' (but other parameters do)
  - [ř. 109](../Src/ARBot.Common/Localization/CorridorLocalizer.cs#L109) CS1573: Parameter 'origin' has no matching param tag in the XML comment for 'CorridorLocalizer.CorridorLocalizer(AsyncFusionEngine, RoadNetwork, GeoReference, CorridorLocalizerConfig, int)' (but other parameters do)
  - [ř. 110](../Src/ARBot.Common/Localization/CorridorLocalizer.cs#L110) CS1573: Parameter 'config' has no matching param tag in the XML comment for 'CorridorLocalizer.CorridorLocalizer(AsyncFusionEngine, RoadNetwork, GeoReference, CorridorLocalizerConfig, int)' (but other parameters do)
- [ARBot.Common/Localization/MapCorrelationResult.cs](../Src/ARBot.Common/Localization/MapCorrelationResult.cs)
  - [ř. 156](../Src/ARBot.Common/Localization/MapCorrelationResult.cs#L156) CS1573: Parameter 't' has no matching param tag in the XML comment for 'MapCorrelationResult.From(DateTime, ScanResult, CorrelationCovariance, int, double, double, MapCorrelatorConfig)' (but other parameters do)
  - [ř. 156](../Src/ARBot.Common/Localization/MapCorrelationResult.cs#L156) CS1573: Parameter 'scan' has no matching param tag in the XML comment for 'MapCorrelationResult.From(DateTime, ScanResult, CorrelationCovariance, int, double, double, MapCorrelatorConfig)' (but other parameters do)
  - [ř. 156](../Src/ARBot.Common/Localization/MapCorrelationResult.cs#L156) CS1573: Parameter 'cov' has no matching param tag in the XML comment for 'MapCorrelationResult.From(DateTime, ScanResult, CorrelationCovariance, int, double, double, MapCorrelatorConfig)' (but other parameters do)
  - [ř. 157](../Src/ARBot.Common/Localization/MapCorrelationResult.cs#L157) CS1573: Parameter 'evidenceCells' has no matching param tag in the XML comment for 'MapCorrelationResult.From(DateTime, ScanResult, CorrelationCovariance, int, double, double, MapCorrelatorConfig)' (but other parameters do)
  - [ř. 158](../Src/ARBot.Common/Localization/MapCorrelationResult.cs#L158) CS1573: Parameter 'cfg' has no matching param tag in the XML comment for 'MapCorrelationResult.From(DateTime, ScanResult, CorrelationCovariance, int, double, double, MapCorrelatorConfig)' (but other parameters do)
- [ARBot.Common/Localization/MapCorrelatorConfig.cs](../Src/ARBot.Common/Localization/MapCorrelatorConfig.cs)
  - [ř. 55](../Src/ARBot.Common/Localization/MapCorrelatorConfig.cs#L55) CS1570: XML comment has badly formed XML -- 'An identifier was expected.'
- [ARBot.Common/Logs/Extensions.cs](../Src/ARBot.Common/Logs/Extensions.cs)
  - [ř. 216](../Src/ARBot.Common/Logs/Extensions.cs#L216) CS1587: XML comment is not placed on a valid language element
- [ARBot.Common/Logs/RoadCorridorMsg.cs](../Src/ARBot.Common/Logs/RoadCorridorMsg.cs)
  - [ř. 106](../Src/ARBot.Common/Logs/RoadCorridorMsg.cs#L106) CS1574: XML comment has cref attribute 'NotParallel' that could not be resolved
- [ARBot.Common/Logs/TraceInfoBridge.cs](../Src/ARBot.Common/Logs/TraceInfoBridge.cs)
  - [ř. 10](../Src/ARBot.Common/Logs/TraceInfoBridge.cs#L10) CS1574: XML comment has cref attribute 'Output' that could not be resolved
  - [ř. 18](../Src/ARBot.Common/Logs/TraceInfoBridge.cs#L18) CS1574: XML comment has cref attribute 'Dropped' that could not be resolved
  - [ř. 20](../Src/ARBot.Common/Logs/TraceInfoBridge.cs#L20) CS1574: XML comment has cref attribute 'Output' that could not be resolved
- [ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs](../Src/ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs)
  - [ř. 77](../Src/ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs#L77) CS1573: Parameter 'start' has no matching param tag in the XML comment for 'MotionArc.Curved(Point2D, double, double, double, double, double, double, double, double)' (but other parameters do)
  - [ř. 77](../Src/ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs#L77) CS1573: Parameter 'startHeading' has no matching param tag in the XML comment for 'MotionArc.Curved(Point2D, double, double, double, double, double, double, double, double)' (but other parameters do)
  - [ř. 78](../Src/ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs#L78) CS1573: Parameter 'startDistance' has no matching param tag in the XML comment for 'MotionArc.Curved(Point2D, double, double, double, double, double, double, double, double)' (but other parameters do)
  - [ř. 78](../Src/ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs#L78) CS1573: Parameter 'startTime' has no matching param tag in the XML comment for 'MotionArc.Curved(Point2D, double, double, double, double, double, double, double, double)' (but other parameters do)
  - [ř. 78](../Src/ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs#L78) CS1573: Parameter 'endTime' has no matching param tag in the XML comment for 'MotionArc.Curved(Point2D, double, double, double, double, double, double, double, double)' (but other parameters do)
  - [ř. 78](../Src/ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs#L78) CS1573: Parameter 'startSigma' has no matching param tag in the XML comment for 'MotionArc.Curved(Point2D, double, double, double, double, double, double, double, double)' (but other parameters do)
  - [ř. 78](../Src/ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs#L78) CS1573: Parameter 'endSigma' has no matching param tag in the XML comment for 'MotionArc.Curved(Point2D, double, double, double, double, double, double, double, double)' (but other parameters do)
- [ARBot.Common/Maps/OsmNav/Colider/RobotFootprint.cs](../Src/ARBot.Common/Maps/OsmNav/Colider/RobotFootprint.cs)
  - [ř. 7](../Src/ARBot.Common/Maps/OsmNav/Colider/RobotFootprint.cs#L7) CS1574: XML comment has cref attribute 'Collider' that could not be resolved
- [ARBot.Common/Maps/OsmNav/Navigation/GlobalNavigator.cs](../Src/ARBot.Common/Maps/OsmNav/Navigation/GlobalNavigator.cs)
  - [ř. 346](../Src/ARBot.Common/Maps/OsmNav/Navigation/GlobalNavigator.cs#L346) CS1573: Parameter 'emergencyStopActive' has no matching param tag in the XML comment for 'GlobalNavigator.OnDriveCommand(bool, bool)' (but other parameters do)
- [ARBot.Common/Occupancy/LocalNavigator.cs](../Src/ARBot.Common/Occupancy/LocalNavigator.cs)
  - [ř. 29](../Src/ARBot.Common/Occupancy/LocalNavigator.cs#L29) CS1574: XML comment has cref attribute 'TimeStamp' that could not be resolved
  - [ř. 249](../Src/ARBot.Common/Occupancy/LocalNavigator.cs#L249) CS1573: Parameter 'worldX' has no matching param tag in the XML comment for 'LocalNavigator.SetGoal(double, double, double, double)' (but other parameters do)
  - [ř. 249](../Src/ARBot.Common/Occupancy/LocalNavigator.cs#L249) CS1573: Parameter 'worldY' has no matching param tag in the XML comment for 'LocalNavigator.SetGoal(double, double, double, double)' (but other parameters do)
  - [ř. 250](../Src/ARBot.Common/Occupancy/LocalNavigator.cs#L250) CS1573: Parameter 'goalRadiusM' has no matching param tag in the XML comment for 'LocalNavigator.SetGoal(double, double, double, double)' (but other parameters do)
- [ARBot.Common/Occupancy/LocalPathPlanner.cs](../Src/ARBot.Common/Occupancy/LocalPathPlanner.cs)
  - [ř. 374](../Src/ARBot.Common/Occupancy/LocalPathPlanner.cs#L374) CS1570: XML comment has badly formed XML -- 'Reference to undefined entity 'ge'.'
  - [ř. 626](../Src/ARBot.Common/Occupancy/LocalPathPlanner.cs#L626) CS1573: Parameter 'iG' has no matching param tag in the XML comment for 'LocalPathPlanner.ClassifyGoalZone(int, int, out bool, out bool)' (but other parameters do)
  - [ř. 626](../Src/ARBot.Common/Occupancy/LocalPathPlanner.cs#L626) CS1573: Parameter 'jG' has no matching param tag in the XML comment for 'LocalPathPlanner.ClassifyGoalZone(int, int, out bool, out bool)' (but other parameters do)
- [ARBot.Common/Occupancy/OccupancyIntegrator.cs](../Src/ARBot.Common/Occupancy/OccupancyIntegrator.cs)
  - [ř. 383](../Src/ARBot.Common/Occupancy/OccupancyIntegrator.cs#L383) CS1573: Parameter 'azimuth' has no matching param tag in the XML comment for 'OccupancyIntegrator.InShadow(int, int, PolarTraversabilityGrid, double, bool)' (but other parameters do)
  - [ř. 383](../Src/ARBot.Common/Occupancy/OccupancyIntegrator.cs#L383) CS1573: Parameter 'polar' has no matching param tag in the XML comment for 'OccupancyIntegrator.InShadow(int, int, PolarTraversabilityGrid, double, bool)' (but other parameters do)
  - [ř. 383](../Src/ARBot.Common/Occupancy/OccupancyIntegrator.cs#L383) CS1573: Parameter 'range' has no matching param tag in the XML comment for 'OccupancyIntegrator.InShadow(int, int, PolarTraversabilityGrid, double, bool)' (but other parameters do)
  - [ř. 383](../Src/ARBot.Common/Occupancy/OccupancyIntegrator.cs#L383) CS1573: Parameter 'useDepth' has no matching param tag in the XML comment for 'OccupancyIntegrator.InShadow(int, int, PolarTraversabilityGrid, double, bool)' (but other parameters do)
- [ARBot.Common/Occupancy/PathCollision.cs](../Src/ARBot.Common/Occupancy/PathCollision.cs)
  - [ř. 40](../Src/ARBot.Common/Occupancy/PathCollision.cs#L40) CS1573: Parameter 'grid' has no matching param tag in the XML comment for 'PathCollision.Collides(OccupancyGrid, ClearanceField, LocalPlannerConfig, RegulatorWayPoint[], double, double, double, bool, out double)' (but other parameters do)
  - [ř. 40](../Src/ARBot.Common/Occupancy/PathCollision.cs#L40) CS1573: Parameter 'field' has no matching param tag in the XML comment for 'PathCollision.Collides(OccupancyGrid, ClearanceField, LocalPlannerConfig, RegulatorWayPoint[], double, double, double, bool, out double)' (but other parameters do)
  - [ř. 40](../Src/ARBot.Common/Occupancy/PathCollision.cs#L40) CS1573: Parameter 'cfg' has no matching param tag in the XML comment for 'PathCollision.Collides(OccupancyGrid, ClearanceField, LocalPlannerConfig, RegulatorWayPoint[], double, double, double, bool, out double)' (but other parameters do)
  - [ř. 41](../Src/ARBot.Common/Occupancy/PathCollision.cs#L41) CS1573: Parameter 'path' has no matching param tag in the XML comment for 'PathCollision.Collides(OccupancyGrid, ClearanceField, LocalPlannerConfig, RegulatorWayPoint[], double, double, double, bool, out double)' (but other parameters do)
  - [ř. 41](../Src/ARBot.Common/Occupancy/PathCollision.cs#L41) CS1573: Parameter 'robotX' has no matching param tag in the XML comment for 'PathCollision.Collides(OccupancyGrid, ClearanceField, LocalPlannerConfig, RegulatorWayPoint[], double, double, double, bool, out double)' (but other parameters do)
  - [ř. 41](../Src/ARBot.Common/Occupancy/PathCollision.cs#L41) CS1573: Parameter 'robotY' has no matching param tag in the XML comment for 'PathCollision.Collides(OccupancyGrid, ClearanceField, LocalPlannerConfig, RegulatorWayPoint[], double, double, double, bool, out double)' (but other parameters do)
- [ARBot.Common/Regulators/TrapezoidMotionProfile.cs](../Src/ARBot.Common/Regulators/TrapezoidMotionProfile.cs)
  - [ř. 8](../Src/ARBot.Common/Regulators/TrapezoidMotionProfile.cs#L8) CS1574: XML comment has cref attribute 'Dist2Speed2' that could not be resolved
  - [ř. 90](../Src/ARBot.Common/Regulators/TrapezoidMotionProfile.cs#L90) CS1574: XML comment has cref attribute 'Dist2Speed2' that could not be resolved
- [ARBot.Common/Telemetry/TelemetrySeries.cs](../Src/ARBot.Common/Telemetry/TelemetrySeries.cs)
  - [ř. 107](../Src/ARBot.Common/Telemetry/TelemetrySeries.cs#L107) CS1570: XML comment has badly formed XML -- 'Reference to undefined entity 'le'.'
- [ARBot.Common/Vision/BackProjectProcessor.cs](../Src/ARBot.Common/Vision/BackProjectProcessor.cs)
  - [ř. 12](../Src/ARBot.Common/Vision/BackProjectProcessor.cs#L12) CS1574: XML comment has cref attribute 'Blob' that could not be resolved
- [ARBot.Common/Vision/ImageLayer.cs](../Src/ARBot.Common/Vision/ImageLayer.cs)
  - [ř. 18](../Src/ARBot.Common/Vision/ImageLayer.cs#L18) CS1574: XML comment has cref attribute 'Blob' that could not be resolved
- [ARBot.Common/Vision/MessageImageLayers.cs](../Src/ARBot.Common/Vision/MessageImageLayers.cs)
  - [ř. 11](../Src/ARBot.Common/Vision/MessageImageLayers.cs#L11) CS1574: XML comment has cref attribute 'Blob' that could not be resolved
- [ARBot.Common/Vision/SceneProfile.cs](../Src/ARBot.Common/Vision/SceneProfile.cs)
  - [ř. 95](../Src/ARBot.Common/Vision/SceneProfile.cs#L95) CS1573: Parameter 'depth' has no matching param tag in the XML comment for 'SceneProfile.Extract(Image<Gray16>, IDepthCameraProjection, PolarTraversabilityGrid, int, PolarGridConfig, int)' (but other parameters do)
  - [ř. 95](../Src/ARBot.Common/Vision/SceneProfile.cs#L95) CS1573: Parameter 'proj' has no matching param tag in the XML comment for 'SceneProfile.Extract(Image<Gray16>, IDepthCameraProjection, PolarTraversabilityGrid, int, PolarGridConfig, int)' (but other parameters do)
  - [ř. 96](../Src/ARBot.Common/Vision/SceneProfile.cs#L96) CS1573: Parameter 'grid' has no matching param tag in the XML comment for 'SceneProfile.Extract(Image<Gray16>, IDepthCameraProjection, PolarTraversabilityGrid, int, PolarGridConfig, int)' (but other parameters do)
  - [ř. 96](../Src/ARBot.Common/Vision/SceneProfile.cs#L96) CS1573: Parameter 'azimuth' has no matching param tag in the XML comment for 'SceneProfile.Extract(Image<Gray16>, IDepthCameraProjection, PolarTraversabilityGrid, int, PolarGridConfig, int)' (but other parameters do)
  - [ř. 97](../Src/ARBot.Common/Vision/SceneProfile.cs#L97) CS1573: Parameter 'columnsPerCell' has no matching param tag in the XML comment for 'SceneProfile.Extract(Image<Gray16>, IDepthCameraProjection, PolarTraversabilityGrid, int, PolarGridConfig, int)' (but other parameters do)
- [ARBot.HAL/CameraSettings.cs](../Src/ARBot.HAL/CameraSettings.cs)
  - [ř. 15](../Src/ARBot.HAL/CameraSettings.cs#L15) CS1574: XML comment has cref attribute 'CameraFps' that could not be resolved
- [ARBot.HAL/Devices/Camera/StreamFreezeWatch.cs](../Src/ARBot.HAL/Devices/Camera/StreamFreezeWatch.cs)
  - [ř. 45](../Src/ARBot.HAL/Devices/Camera/StreamFreezeWatch.cs#L45) CS1573: Parameter 'limitSec' has no matching param tag in the XML comment for 'StreamFreezeWatch.StreamFreezeWatch(double, Func<DateTime>)' (but other parameters do)
- [ARBot.HAL/Devices/MotorDriver/SDC2160.cs](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160.cs)
  - [ř. 31](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160.cs#L31) CS1573: Parameter 'maxPossibleSpeed' has no matching param tag in the XML comment for 'SDC2160.SDC2160(IUart, double, double, double, double)' (but other parameters do)
  - [ř. 31](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160.cs#L31) CS1573: Parameter 'speedLimit' has no matching param tag in the XML comment for 'SDC2160.SDC2160(IUart, double, double, double, double)' (but other parameters do)
  - [ř. 31](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160.cs#L31) CS1573: Parameter 'wheelCircumference' has no matching param tag in the XML comment for 'SDC2160.SDC2160(IUart, double, double, double, double)' (but other parameters do)
  - [ř. 31](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160.cs#L31) CS1573: Parameter 'enc2Rotation' has no matching param tag in the XML comment for 'SDC2160.SDC2160(IUart, double, double, double, double)' (but other parameters do)
- [ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs)
  - [ř. 340](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs#L340) CS1573: Parameter 'maxPossibleSpeed' has no matching param tag in the XML comment for 'SDC2160Ex.SDC2160Ex(IUart, double, double, double, double)' (but other parameters do)
  - [ř. 340](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs#L340) CS1573: Parameter 'speedLimit' has no matching param tag in the XML comment for 'SDC2160Ex.SDC2160Ex(IUart, double, double, double, double)' (but other parameters do)
  - [ř. 340](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs#L340) CS1573: Parameter 'wheelCircumference' has no matching param tag in the XML comment for 'SDC2160Ex.SDC2160Ex(IUart, double, double, double, double)' (but other parameters do)
  - [ř. 340](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs#L340) CS1573: Parameter 'enc2Rotation' has no matching param tag in the XML comment for 'SDC2160Ex.SDC2160Ex(IUart, double, double, double, double)' (but other parameters do)
  - [ř. 388](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs#L388) CS1572: XML comment has a param tag for 'acceleration', but there is no parameter by that name
  - [ř. 395](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs#L395) CS1573: Parameter 'ramps' has no matching param tag in the XML comment for 'SDC2160Ex.SetRamps(MotorRamps)' (but other parameters do)
- [ARBot.HAL/Devices/NeoPixel/SpiNeoPixelDriver.cs](../Src/ARBot.HAL/Devices/NeoPixel/SpiNeoPixelDriver.cs)
  - [ř. 59](../Src/ARBot.HAL/Devices/NeoPixel/SpiNeoPixelDriver.cs#L59) CS1572: XML comment has a param tag for 'spi', but there is no parameter by that name
  - [ř. 60](../Src/ARBot.HAL/Devices/NeoPixel/SpiNeoPixelDriver.cs#L60) CS1572: XML comment has a param tag for 'clockDivisor', but there is no parameter by that name
  - [ř. 62](../Src/ARBot.HAL/Devices/NeoPixel/SpiNeoPixelDriver.cs#L62) CS1572: XML comment has a param tag for 'cs', but there is no parameter by that name
- [ARBot.HAL/Devices/Spi/FTDISpi.cs](../Src/ARBot.HAL/Devices/Spi/FTDISpi.cs)
  - [ř. 768](../Src/ARBot.HAL/Devices/Spi/FTDISpi.cs#L768) CS1573: Parameter 'timeOut' has no matching param tag in the XML comment for 'FTDISpi.GetToken(bool, uint, int)' (but other parameters do)
- [ARBot.HAL/Devices/Uart/Uart.cs](../Src/ARBot.HAL/Devices/Uart/Uart.cs)
  - [ř. 94](../Src/ARBot.HAL/Devices/Uart/Uart.cs#L94) CS1573: Parameter 'name' has no matching param tag in the XML comment for 'Uart.Uart(string, string, int?, string)' (but other parameters do)
- [ARBot.HAL/NMEA/GgaMessage.cs](../Src/ARBot.HAL/NMEA/GgaMessage.cs)
  - [ř. 13](../Src/ARBot.HAL/NMEA/GgaMessage.cs#L13) CS1574: XML comment has cref attribute 'Gga' that could not be resolved
- [ARBot.HAL/NMEA/VtgMessage.cs](../Src/ARBot.HAL/NMEA/VtgMessage.cs)
  - [ř. 18](../Src/ARBot.HAL/NMEA/VtgMessage.cs#L18) CS1574: XML comment has cref attribute 'Vtg' that could not be resolved
- [ARBot.HALArmbian/Devices/Camera/D435Camera.cs](../Src/ARBot.HALArmbian/Devices/Camera/D435Camera.cs)
  - [ř. 589](../Src/ARBot.HALArmbian/Devices/Camera/D435Camera.cs#L589) CS1574: XML comment has cref attribute 'ReleaseForRecovery' that could not be resolved
- [ARBot.Runtime/Robot/ARBotRuntime.cs](../Src/ARBot.Runtime/Robot/ARBotRuntime.cs)
  - [ř. 43](../Src/ARBot.Runtime/Robot/ARBotRuntime.cs#L43) CS1570: XML comment has badly formed XML -- 'Reference to undefined entity 'cup'.'
  - [ř. 125](../Src/ARBot.Runtime/Robot/ARBotRuntime.cs#L125) CS1570: XML comment has badly formed XML -- 'Reference to undefined entity 'cup'.'
- [ARBot.Runtime/Robot/CameraRecoverySupervisor.cs](../Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs)
  - [ř. 127](../Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs#L127) CS1573: Parameter 'hw' has no matching param tag in the XML comment for 'CameraRecoverySupervisor.CameraRecoverySupervisor(ARBotHW, Func<IDriveHold>)' (but other parameters do)
  - [ř. 270](../Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs#L270) CS1573: Parameter 'hold' has no matching param tag in the XML comment for 'CameraRecoverySupervisor.ZotavPodDrzenim(IDriveHold, string, IEnumerable<ICamera>, Action, WaitHandle, TimeSpan, TimeSpan, out bool)' (but other parameters do)
  - [ř. 270](../Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs#L270) CS1573: Parameter 'duvod' has no matching param tag in the XML comment for 'CameraRecoverySupervisor.ZotavPodDrzenim(IDriveHold, string, IEnumerable<ICamera>, Action, WaitHandle, TimeSpan, TimeSpan, out bool)' (but other parameters do)
  - [ř. 270](../Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs#L270) CS1573: Parameter 'kamery' has no matching param tag in the XML comment for 'CameraRecoverySupervisor.ZotavPodDrzenim(IDriveHold, string, IEnumerable<ICamera>, Action, WaitHandle, TimeSpan, TimeSpan, out bool)' (but other parameters do)
  - [ř. 271](../Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs#L271) CS1573: Parameter 'zotav' has no matching param tag in the XML comment for 'CameraRecoverySupervisor.ZotavPodDrzenim(IDriveHold, string, IEnumerable<ICamera>, Action, WaitHandle, TimeSpan, TimeSpan, out bool)' (but other parameters do)
  - [ř. 271](../Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs#L271) CS1573: Parameter 'konec' has no matching param tag in the XML comment for 'CameraRecoverySupervisor.ZotavPodDrzenim(IDriveHold, string, IEnumerable<ICamera>, Action, WaitHandle, TimeSpan, TimeSpan, out bool)' (but other parameters do)
  - [ř. 271](../Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs#L271) CS1573: Parameter 'staniTimeout' has no matching param tag in the XML comment for 'CameraRecoverySupervisor.ZotavPodDrzenim(IDriveHold, string, IEnumerable<ICamera>, Action, WaitHandle, TimeSpan, TimeSpan, out bool)' (but other parameters do)
  - [ř. 271](../Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs#L271) CS1573: Parameter 'snimekTimeout' has no matching param tag in the XML comment for 'CameraRecoverySupervisor.ZotavPodDrzenim(IDriveHold, string, IEnumerable<ICamera>, Action, WaitHandle, TimeSpan, TimeSpan, out bool)' (but other parameters do)
  - [ř. 333](../Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs#L333) CS1587: XML comment is not placed on a valid language element
- [ARBot.Runtime/SingleInstanceLock.cs](../Src/ARBot.Runtime/SingleInstanceLock.cs)
  - [ř. 47](../Src/ARBot.Runtime/SingleInstanceLock.cs#L47) CS1573: Parameter 'error' has no matching param tag in the XML comment for 'SingleInstanceLock.TryAcquire(string, out string)' (but other parameters do)
- [ARBot.Runtime/Web/WebPreviewServer.cs](../Src/ARBot.Runtime/Web/WebPreviewServer.cs)
  - [ř. 238](../Src/ARBot.Runtime/Web/WebPreviewServer.cs#L238) CS1573: Parameter 's' has no matching param tag in the XML comment for 'WebPreviewServer.HandleMagCalWrite(Stream, HttpRequestLine, bool)' (but other parameters do)
  - [ř. 238](../Src/ARBot.Runtime/Web/WebPreviewServer.cs#L238) CS1573: Parameter 'req' has no matching param tag in the XML comment for 'WebPreviewServer.HandleMagCalWrite(Stream, HttpRequestLine, bool)' (but other parameters do)
- [ARBot.Runtime/Web/WebStatus.cs](../Src/ARBot.Runtime/Web/WebStatus.cs)
  - [ř. 60](../Src/ARBot.Runtime/Web/WebStatus.cs#L60) CS1574: XML comment has cref attribute 'Odometer' that could not be resolved
  - [ř. 1189](../Src/ARBot.Runtime/Web/WebStatus.cs#L1189) CS1574: XML comment has cref attribute 'DefaultMeasurementMapper' that could not be resolved
- [ARBot/Telemetry/TelemetryColumns.cs](../Src/ARBot/Telemetry/TelemetryColumns.cs)
  - [ř. 495](../Src/ARBot/Telemetry/TelemetryColumns.cs#L495) CS1573: Parameter 'header' has no matching param tag in the XML comment for 'TelemetryColumns.Num<T>(string, Func<T, double?>, string, string)' (but other parameters do)
  - [ř. 495](../Src/ARBot/Telemetry/TelemetryColumns.cs#L495) CS1573: Parameter 'value' has no matching param tag in the XML comment for 'TelemetryColumns.Num<T>(string, Func<T, double?>, string, string)' (but other parameters do)
  - [ř. 496](../Src/ARBot/Telemetry/TelemetryColumns.cs#L496) CS1573: Parameter 'format' has no matching param tag in the XML comment for 'TelemetryColumns.Num<T>(string, Func<T, double?>, string, string)' (but other parameters do)
- [ARBot/ViewModels/CameraDocument.cs](../Src/ARBot/ViewModels/CameraDocument.cs)
  - [ř. 247](../Src/ARBot/ViewModels/CameraDocument.cs#L247) CS1574: XML comment has cref attribute 'OpenSensorDocument' that could not be resolved
- [ARBot/ViewModels/DockFactory.cs](../Src/ARBot/ViewModels/DockFactory.cs)
  - [ř. 43](../Src/ARBot/ViewModels/DockFactory.cs#L43) CS1574: XML comment has cref attribute 'DefaultHostWindowLocator' that could not be resolved
- [ARBot/ViewModels/ImageDocument.cs](../Src/ARBot/ViewModels/ImageDocument.cs)
  - [ř. 21](../Src/ARBot/ViewModels/ImageDocument.cs#L21) CS1574: XML comment has cref attribute 'Blob' that could not be resolved
  - [ř. 22](../Src/ARBot/ViewModels/ImageDocument.cs#L22) CS1574: XML comment has cref attribute 'CameraFrame' that could not be resolved
  - [ř. 556](../Src/ARBot/ViewModels/ImageDocument.cs#L556) CS1573: Parameter 'baseName' has no matching param tag in the XML comment for 'ImageDocument.BuildCursorInfo(string, string, int, int, int, int)' (but other parameters do)
  - [ř. 556](../Src/ARBot/ViewModels/ImageDocument.cs#L556) CS1573: Parameter 'overlayName' has no matching param tag in the XML comment for 'ImageDocument.BuildCursorInfo(string, string, int, int, int, int)' (but other parameters do)
  - [ř. 576](../Src/ARBot/ViewModels/ImageDocument.cs#L576) CS1573: Parameter 'layerName' has no matching param tag in the XML comment for 'ImageDocument.DescribePixel(string, int, int, int, int)' (but other parameters do)
  - [ř. 648](../Src/ARBot/ViewModels/ImageDocument.cs#L648) CS1573: Parameter 'slot' has no matching param tag in the XML comment for 'ImageDocument.SetSlotImage(ImageDocument.Slot, WriteableBitmap, string, int, int)' (but other parameters do)
  - [ř. 648](../Src/ARBot/ViewModels/ImageDocument.cs#L648) CS1573: Parameter 'bmp' has no matching param tag in the XML comment for 'ImageDocument.SetSlotImage(ImageDocument.Slot, WriteableBitmap, string, int, int)' (but other parameters do)
  - [ř. 648](../Src/ARBot/ViewModels/ImageDocument.cs#L648) CS1573: Parameter 'info' has no matching param tag in the XML comment for 'ImageDocument.SetSlotImage(ImageDocument.Slot, WriteableBitmap, string, int, int)' (but other parameters do)
  - [ř. 722](../Src/ARBot/ViewModels/ImageDocument.cs#L722) CS1573: Parameter 'layer' has no matching param tag in the XML comment for 'ImageDocument.Render(ImageLayer, bool)' (but other parameters do)
- [ARBot/ViewModels/MainWindowViewModel.cs](../Src/ARBot/ViewModels/MainWindowViewModel.cs)
  - [ř. 564](../Src/ARBot/ViewModels/MainWindowViewModel.cs#L564) CS1574: XML comment has cref attribute 'RepoPaths' that could not be resolved
  - [ř. 581](../Src/ARBot/ViewModels/MainWindowViewModel.cs#L581) CS1734: XML comment on 'MainWindowViewModel.ViewMode()' has a paramref tag for 'file', but there is no parameter by that name
- [ARBot/ViewModels/ReplayNavTool.cs](../Src/ARBot/ViewModels/ReplayNavTool.cs)
  - [ř. 14](../Src/ARBot/ViewModels/ReplayNavTool.cs#L14) CS1570: XML comment has badly formed XML -- 'Reference to undefined entity 'le'.'
- [ARBot/ViewModels/TelemetryDocument.cs](../Src/ARBot/ViewModels/TelemetryDocument.cs)
  - [ř. 241](../Src/ARBot/ViewModels/TelemetryDocument.cs#L241) CS1573: Parameter 'task' has no matching param tag in the XML comment for 'TelemetryDocument.Apply(Task<TelemetryTable>, CancellationTokenSource)' (but other parameters do)
  - [ř. 461](../Src/ARBot/ViewModels/TelemetryDocument.cs#L461) CS1570: XML comment has badly formed XML -- 'Reference to undefined entity 'le'.'
  - [ř. 586](../Src/ARBot/ViewModels/TelemetryDocument.cs#L586) CS1571: XML comment has a duplicate param tag for 'Series'
  - [ř. 587](../Src/ARBot/ViewModels/TelemetryDocument.cs#L587) CS1571: XML comment has a duplicate param tag for 'Open'
- [ARBot/ViewModels/WorldViewDocument.cs](../Src/ARBot/ViewModels/WorldViewDocument.cs)
  - [ř. 1830](../Src/ARBot/ViewModels/WorldViewDocument.cs#L1830) CS1574: XML comment has cref attribute 'GoalZones' that could not be resolved
- [ARBot/Views/Controls/RobotCentricControl.cs](../Src/ARBot/Views/Controls/RobotCentricControl.cs)
  - [ř. 24](../Src/ARBot/Views/Controls/RobotCentricControl.cs#L24) CS1574: XML comment has cref attribute 'AffectsRender{T}' that could not be resolved

## Dlouhé metody bez komentáře (tělo ≥ 40 řádků, bez testů)

Celkem 31, z toho 9 bez komentáře i v hlavičce. Seřazeno podle délky:

| řádků | metoda | hlavička | soubor |
|---:|---|---|---|
| 235 | `Program.Usage` | — | [ARBot.Analyze/Program.cs](../Src/ARBot.Analyze/Program.cs#L435) |
| 113 | `OkluzeReport.Tisk` | — | [ARBot.Analyze/OkluzeReport.cs](../Src/ARBot.Analyze/OkluzeReport.cs#L524) |
| 91 | `Extensions.PathEdges3` | ano | [ARBot.Common/Logs/Extensions.cs](../Src/ARBot.Common/Logs/Extensions.cs#L648) |
| 67 | `SceneProfileControl.DrawHover` | — | [ARBot/Views/Controls/SceneProfileControl.cs](../Src/ARBot/Views/Controls/SceneProfileControl.cs#L231) |
| 62 | `DrawEngine.ClipLine` | — | [ARBot.Common/Common/DrawEngine.cs](../Src/ARBot.Common/Common/DrawEngine.cs#L44) |
| 62 | `DrawEngine.Line` | — | [ARBot.Common/Common/DrawEngine.cs](../Src/ARBot.Common/Common/DrawEngine.cs#L128) |
| 61 | `Extensions.PathEdges2` | ano | [ARBot.Common/Logs/Extensions.cs](../Src/ARBot.Common/Logs/Extensions.cs#L581) |
| 56 | `NativeComputeUnit (konstruktor)` | ano | [ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs#L797) |
| 55 | `Clipper.SwapPositionsInSEL` | ano | [ARBot.Common/Common/clipper.cs](../Src/ARBot.Common/Common/clipper.cs#L2025) |
| 55 | `MessageReader.Read` | ano | [ARBot.Common/Communication/MessageReader.cs](../Src/ARBot.Common/Communication/MessageReader.cs#L26) |
| 55 | `GraphNavigationMsg.FromData` | ano | [ARBot.Common/Logs/GraphNavigationMsg.cs](../Src/ARBot.Common/Logs/GraphNavigationMsg.cs#L278) |
| 53 | `NmeaMessage.Parse` | ano | [ARBot.HAL/NMEA/NmeaMessage.cs](../Src/ARBot.HAL/NMEA/NmeaMessage.cs#L38) |
| 52 | `HeadingReferencesReport.DriftAgainstGyro` | ano | [ARBot.Analyze/HeadingReferencesReport.cs](../Src/ARBot.Analyze/HeadingReferencesReport.cs#L463) |
| 51 | `Vn100Report.FieldVsTemperature` | ano | [ARBot.Analyze/Vn100Report.cs](../Src/ARBot.Analyze/Vn100Report.cs#L146) |
| 51 | `ScreenRecorder.StopAsync` | ano | [ARBot/Diagnostics/ScreenRecorder.cs](../Src/ARBot/Diagnostics/ScreenRecorder.cs#L299) |
| 50 | `AssocDump.Build` | — | [ARBot.Analyze/FusionReplayReport.cs](../Src/ARBot.Analyze/FusionReplayReport.cs#L635) |
| 49 | `Clipper.DoMaxima` | ano | [ARBot.Common/Common/clipper.cs](../Src/ARBot.Common/Common/clipper.cs#L3273) |
| 48 | `CorridorStdReport.Blok4Pricne` | — | [ARBot.Analyze/CorridorStdReport.cs](../Src/ARBot.Analyze/CorridorStdReport.cs#L189) |
| 47 | `BackProjectCompare.Run` | ano | [ARBot.Analyze/BackProjectCompare.cs](../Src/ARBot.Analyze/BackProjectCompare.cs#L40) |
| 47 | `CameraProjection.UnDistort` | ano | [ARBot.Common/Coordinates/CameraProjection.cs](../Src/ARBot.Common/Coordinates/CameraProjection.cs#L202) |
| 45 | `PerfReport.Run` | ano | [ARBot.Analyze/PerfReport.cs](../Src/ARBot.Analyze/PerfReport.cs#L45) |
| 44 | `MissionState.ToLogMessage` | ano | [ARBot.Common/Missions/MissionState.cs](../Src/ARBot.Common/Missions/MissionState.cs#L97) |
| 43 | `ZasekReport.Dijkstra` | ano | [ARBot.Analyze/ZasekReport.cs](../Src/ARBot.Analyze/ZasekReport.cs#L769) |
| 43 | `MessageIndex.TryReadHeader` | ano | [ARBot.Common/Communication/MessageIndex.cs](../Src/ARBot.Common/Communication/MessageIndex.cs#L343) |
| 43 | `IMUState.QuaternionFromRotationMatrix` | — | [ARBot.Common/Models/IMUState.cs](../Src/ARBot.Common/Models/IMUState.cs#L313) |
| 43 | `JbdProtocol.TryParseBasic` | ano | [ARBot.HAL/Devices/Bms/JbdProtocol.cs](../Src/ARBot.HAL/Devices/Bms/JbdProtocol.cs#L129) |
| 42 | `CorrectionsReport.Run` | — | [ARBot.Analyze/CorrectionsReport.cs](../Src/ARBot.Analyze/CorrectionsReport.cs#L36) |
| 41 | `Clipper.AddLocalMinPoly` | ano | [ARBot.Common/Common/clipper.cs](../Src/ARBot.Common/Common/clipper.cs#L2100) |
| 41 | `SyntheticFrameRenderer.RenderDepth` | ano | [ARBot.Common/Vision/Synthetic/SyntheticFrameRenderer.cs](../Src/ARBot.Common/Vision/Synthetic/SyntheticFrameRenderer.cs#L53) |
| 40 | `FusionReplayReport.RunPredstih` | ano | [ARBot.Analyze/FusionReplayReport.cs](../Src/ARBot.Analyze/FusionReplayReport.cs#L1552) |
| 40 | `TrapezoidMotionProfile.Compute` | ano | [ARBot.Common/Regulators/TrapezoidMotionProfile.cs](../Src/ARBot.Common/Regulators/TrapezoidMotionProfile.cs#L94) |

## Typy bez odkazu z jiného místa (16, kandidáti na mrtvý kód)

Typ nejvyšší úrovně, na který mimo jeho vlastní deklaraci nevede žádný identifikátor v `Src/` ani zmínka
v `.axaml`. Reflexi a použití z jiného repozitáře to nevidí, takže **ověřit ručně**; o vyřazení rozhoduje autor.

- **ARBot.Common:** [`PathEdge2`](../Src/ARBot.Common/Common/PathEdge2.cs#L12), [`ClipperOffset`](../Src/ARBot.Common/Common/clipper.cs#L4432), [`MoveScale2DTransformation`](../Src/ARBot.Common/Coordinates/MoveScale2DTransformation.cs#L11), [`PoseMeasurement`](../Src/ARBot.Common/Fusion/Measurements.cs#L137)
- **ARBot.HAL:** [`ControlRegisterGPIO`](../Src/ARBot.HAL/ControlRegisterGPIO.cs#L9), [`VN100IMU`](../Src/ARBot.HAL/Devices/AHRS/VN100IMU.cs#L22), [`NmeaGps`](../Src/ARBot.HAL/Devices/GPS/NmeaGps.cs#L18), [`Storm32`](../Src/ARBot.HAL/Devices/Gimbal/Storm32.cs#L15), [`SSC32ServoDriver`](../Src/ARBot.HAL/Devices/Servo/SSC32ServoDriver.cs#L11), [`SRF08`](../Src/ARBot.HAL/Devices/Sonar/SRF08.cs#L11), [`GPIOBus`](../Src/ARBot.HAL/GPIOBus.cs#L10), [`ISndGenerator`](../Src/ARBot.HAL/ISndGenerator.cs#L9)
- **ARBot.HALArmbian:** [`UartNative`](../Src/ARBot.HALArmbian/Devices/Uart/UartNative.cs#L13)
- **ARBot.HALWindows:** [`T265TrackingCameraNative`](../Src/ARBot.HALWindows/Devices/Camera/T265TrackingCameraNative.cs#L15), [`FTD2xxNeoPixelDriver`](../Src/ARBot.HALWindows/Devices/NeoPixel/FTD2xxNeoPixelDriver.cs#L11), [`FTDISpiNeoPixelDriver`](../Src/ARBot.HALWindows/Devices/NeoPixel/FTDISpiNeoPixelDriver.cs#L12)

## Jazyk komentářů

Řádky komentářů včetně `///`. „Anglicky“ je odhad podle typických slov, slouží jen k nalezení souborů.

| projekt | řádků komentářů | s diakritikou | anglicky (odhad) |
|---|---:|---:|---:|
| ARBot.Common | 17 912 | 5,9 % | 3,6 % |
| ARBot.HAL | 2 738 | 12,2 % | 8,3 % |
| ARBot.HALArmbian | 760 | 9,7 % | 5,8 % |
| ARBot.HALWindows | 486 | 1,2 % | 4,1 % |
| ARBot.Runtime | 2 634 | 8,5 % | 1,4 % |
| ARBot | 3 455 | 22,4 % | 0,9 % |
| ARBot.Analyze | 4 466 | 12,9 % | 1,3 % |
| ARBot.Headless | 87 | 10,3 % | 0,0 % |
| ARBot.Record | 13 | 7,7 % | 0,0 % |
| ARBot.Common.Tests | 6 606 | 13,8 % | 1,7 % |
| ARBot.HAL.Tests | 673 | 16,0 % | 1,5 % |
| ARBot.Runtime.Tests | 429 | 18,2 % | 0,9 % |
| **celkem** | 40 259 | 10,3 % | 2,9 % |

Nejvíc anglických řádků (mimo testy):

- [ARBot.Common/Common/clipper.cs](../Src/ARBot.Common/Common/clipper.cs) (186)
- [ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs) (61)
- [ARBot.Common/Algorithms/ML/RANSAC.cs](../Src/ARBot.Common/Algorithms/ML/RANSAC.cs) (58)
- [ARBot.Common/Logs/Extensions.cs](../Src/ARBot.Common/Logs/Extensions.cs) (45)
- [ARBot.Common/Common/Image.cs](../Src/ARBot.Common/Common/Image.cs) (37)
- [ARBot.Common/Common/Conversions.cs](../Src/ARBot.Common/Common/Conversions.cs) (26)
- [ARBot.Common/Common/Point2D.cs](../Src/ARBot.Common/Common/Point2D.cs) (19)
- [ARBot.HAL/Devices/MotorDriver/MD23.cs](../Src/ARBot.HAL/Devices/MotorDriver/MD23.cs) (19)
- [ARBot.HAL/Devices/Spi/FTDISpi.cs](../Src/ARBot.HAL/Devices/Spi/FTDISpi.cs) (19)
- [ARBot.HAL/Devices/Uart/Uart.cs](../Src/ARBot.HAL/Devices/Uart/Uart.cs) (15)
- [ARBot.HAL/NMEA/NmeaMessage.cs](../Src/ARBot.HAL/NMEA/NmeaMessage.cs) (15)
- [ARBot.Common/Common/Line2D.cs](../Src/ARBot.Common/Common/Line2D.cs) (14)
- [ARBot.HALArmbian/Devices/Uart/UartNative.cs](../Src/ARBot.HALArmbian/Devices/Uart/UartNative.cs) (14)
- [ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs) (13)
- [ARBot.Runtime/Robot/ARBotRuntime.cs](../Src/ARBot.Runtime/Robot/ARBotRuntime.cs) (13)
