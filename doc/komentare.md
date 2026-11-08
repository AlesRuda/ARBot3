# Komentáře v kódu — stav (generováno)

> Generuje `dotnet run tools/komentare.cs`: audit build (`-p:ArbotDocAudit=true`, x64) dá varování
> kompilátoru k XML dokumentaci, zbytek je rozbor zdrojáků Roslynem. **Neupravovat ručně.**
> Plán a pravidla: [plan-komentare-kodu.md](plan-komentare-kodu.md). `ThirdParty/`, `bin/` a `obj/`
> se neměří. CS1591 = veřejný typ nebo člen bez XML dokumentace; vadné = CS1570–CS1574, CS1587 a další
> (komentář, který neodpovídá kódu).

## Souhrn po projektech

| skupina | projekt | souborů | řádků kódu | `///` na 100 ř. kódu | CS1591 | vadné XML | metody ≥ 40 ř. bez komentáře |
|---|---|---:|---:|---:|---:|---:|---:|
| knihovny | ARBot.Common | 291 | 34 010 | 42,0 | 1 116 | 0 | 16 |
| knihovny | ARBot.HAL | 65 | 5 678 | 35,0 | 291 | 0 | 2 |
| knihovny | ARBot.HALArmbian | 7 | 1 027 | 54,6 | 3 | 0 | 0 |
| knihovny | ARBot.HALWindows | 7 | 1 018 | 32,0 | 18 | 0 | 0 |
| knihovny | ARBot.Runtime | 18 | 4 735 | 39,7 | 28 | 0 | 0 |
| **knihovny celkem** |  | 388 | 46 468 | 40,9 | 1 456 | 0 | 18 |
| aplikace a nástroje | ARBot | 78 | 10 933 | 21,4 | 221 | 0 | 2 |
| aplikace a nástroje | ARBot.Analyze | 58 | 21 574 | 13,9 | 75 | 0 | 11 |
| aplikace a nástroje | ARBot.Headless | 1 | 210 | 12,9 | 0 | 0 | 0 |
| aplikace a nástroje | ARBot.Record | 1 | 101 | 8,9 | 0 | 0 | 0 |
| **aplikace a nástroje celkem** |  | 138 | 32 818 | 16,4 | 296 | 0 | 13 |
| testy | ARBot.Common.Tests | 212 | 30 562 | 13,9 | 1 339 | 0 | 7 |
| testy | ARBot.HAL.Tests | 30 | 3 172 | 14,2 | 135 | 0 | 0 |
| testy | ARBot.Runtime.Tests | 17 | 2 428 | 12,9 | 138 | 0 | 0 |
| **testy celkem** |  | 259 | 36 162 | 13,9 | 1 612 | 0 | 7 |
| **celkem** |  | 785 | 115 448 | 25,5 | 3 364 | 0 | 38 |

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

## Vadné XML komentáře (0)

Žádné.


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
| 56 | `NativeComputeUnit (konstruktor)` | ano | [ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs](../Src/ARBot.Common/Algorithms/ComputeUnit/NativeComputeUnit.cs#L799) |
| 55 | `Clipper.SwapPositionsInSEL` | ano | [ARBot.Common/Common/clipper.cs](../Src/ARBot.Common/Common/clipper.cs#L2025) |
| 55 | `MessageReader.Read` | ano | [ARBot.Common/Communication/MessageReader.cs](../Src/ARBot.Common/Communication/MessageReader.cs#L26) |
| 55 | `GraphNavigationMsg.FromData` | ano | [ARBot.Common/Logs/GraphNavigationMsg.cs](../Src/ARBot.Common/Logs/GraphNavigationMsg.cs#L278) |
| 53 | `NmeaMessage.Parse` | ano | [ARBot.HAL/NMEA/NmeaMessage.cs](../Src/ARBot.HAL/NMEA/NmeaMessage.cs#L38) |
| 52 | `HeadingReferencesReport.DriftAgainstGyro` | ano | [ARBot.Analyze/HeadingReferencesReport.cs](../Src/ARBot.Analyze/HeadingReferencesReport.cs#L467) |
| 51 | `Vn100Report.FieldVsTemperature` | ano | [ARBot.Analyze/Vn100Report.cs](../Src/ARBot.Analyze/Vn100Report.cs#L146) |
| 51 | `ScreenRecorder.StopAsync` | ano | [ARBot/Diagnostics/ScreenRecorder.cs](../Src/ARBot/Diagnostics/ScreenRecorder.cs#L299) |
| 50 | `AssocDump.Build` | — | [ARBot.Analyze/FusionReplayReport.cs](../Src/ARBot.Analyze/FusionReplayReport.cs#L635) |
| 49 | `Clipper.DoMaxima` | ano | [ARBot.Common/Common/clipper.cs](../Src/ARBot.Common/Common/clipper.cs#L3273) |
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
| ARBot.Common | 18 024 | 5,9 % | 3,6 % |
| ARBot.HAL | 2 753 | 12,2 % | 8,2 % |
| ARBot.HALArmbian | 761 | 9,7 % | 5,8 % |
| ARBot.HALWindows | 486 | 1,2 % | 4,1 % |
| ARBot.Runtime | 2 650 | 8,5 % | 1,4 % |
| ARBot | 3 468 | 22,3 % | 0,9 % |
| ARBot.Analyze | 4 519 | 12,9 % | 1,2 % |
| ARBot.Headless | 87 | 10,3 % | 0,0 % |
| ARBot.Record | 13 | 7,7 % | 0,0 % |
| ARBot.Common.Tests | 6 613 | 13,8 % | 1,7 % |
| ARBot.HAL.Tests | 673 | 16,0 % | 1,5 % |
| ARBot.Runtime.Tests | 429 | 18,2 % | 0,9 % |
| **celkem** | 40 476 | 10,3 % | 2,9 % |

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
