# Dye-Cutting Machine VR Simulator — Technical Documentation & Project Flow

Welcome to the comprehensive technical documentation for the **Dye-Cutting Machine VR Training Simulator**. This document breaks down the end-to-end industrial process flow, categorizes all custom C# scripts by subsystem, details their methods and internal behaviors, and maps out exactly how they interact and connect across the Unity XR Interaction Toolkit (XRI) ecosystem.

---

## Table of Contents
1. [Project Overview & End-to-End Simulation Flow](#1-project-overview--end-to-end-simulation-flow)
2. [Subsystem & Script Architecture Diagram](#2-subsystem--script-architecture-diagram)
3. [Module Breakdown & Script Reference](#3-module-breakdown--script-reference)
   - [3.1 Safety & Entry Module](#31-safety--entry-module)
   - [3.2 Die Disassembly & Bolt Extraction Module](#32-die-disassembly--bolt-extraction-module)
   - [3.3 Trolley & Path Navigation Module](#33-trolley--path-navigation-module)
   - [3.4 Die Transfer State Machine & Crane Module](#34-die-transfer-state-machine--crane-module)
   - [3.5 Cleaning & Quality Inspection Module](#35-cleaning--quality-inspection-module)
   - [3.6 Press Machine Controller & Cycle Module](#36-press-machine-controller--cycle-module)
   - [3.7 Cable, Wire Spool & Scaling Module](#37-cable-wire-spool--scaling-module)
   - [3.8 System & Scene Utilities](#38-system--scene-utilities)
4. [Cross-Script Connection Matrix](#4-cross-script-connection-matrix)

---

## 1. Project Overview & End-to-End Simulation Flow

The simulator takes a trainee through the strict standard operating procedures (SOP) of disassembling an old die from an industrial cutting press, transporting it via an automated trolley and overhead crane, inspecting/cleaning die components, placing a new die component, and executing cutting cycles under both **INCH** (hold to jog) and **SINGLE** (auto-play) machine modes.

### The 8-Step Operational Workflow

```mermaid
graph TD
    Start([1. Start Simulation]) --> S1[Phase 1: Safety & PPE Equipping]
    S1 -->|Equip Helmet, Gloves, Boots, Goggles| S2[Phase 2: Die & Component Disassembly]
    S2 -->|Unscrew Bolts via Wrench Tool| S3[Phase 3: Trolley Placement & Navigation]
    S3 -->|Move Trolley to Tile 6 / Lift Up| S4[Phase 4: Crane & Die Transfer]
    S4 -->|Crane Auto-Attaches Old Die / Transfers to Table| S5[Phase 5: Air Gun Cleaning & Inspection]
    S5 -->|Spray Dye Component & Pass Inspection UI| S6[Phase 6: Component Reassembly & Return]
    S6 -->|Attach Component to Socket / Return Old Die to Machine| S7[Phase 7: Press Machine Operation]
    S7 -->|Select INCH or SINGLE Mode / Dual-Button Press| End([8. Cycle Complete & Auto-Reset])

    classDef startEnd fill:#1e293b,stroke:#38bdf8,stroke-width:2px,color:#fff;
    classDef phase fill:#0f172a,stroke:#64748b,stroke-width:1px,color:#f8fafc;

    class Start,End startEnd;
    class S1,S2,S3,S4,S5,S6,S7 phase;
```

### Detailed Phase Workflow
1. **Safety & Entry Phase (`SafetyKitManager`)**:
   - Trainee enters the environment and must equip four required PPE items: **Helmet**, **Gloves**, **Boots**, and **Goggles**.
   - Touching these items triggers audio feedback, destroys the pickup object, and tracks state. Once all four are worn, attendance/menu UI is unlocked.
2. **Die Disassembly & Bolt Extraction (`BoltSocket`, `ToolSocket`, `BoltNutSocket`, `ProgressiveSocketUnlocker`, `DyeCuttingComponent`)**:
   - Operators use an XR wrench (`WrenchTool`) to unscrew bolts securing the old die and cutting components.
   - Sockets detect tool insertion and rotate bolts (`720°` total rotation) while translating them outward along `extractionDirection`.
   - Once all child bolts in a component are extracted (`OnBoltExtracted`), parent components (`DyeCuttingComponent` or `ProgressiveSocketUnlocker`) unlock their `XRGrabInteractable` so the component can be lifted.
3. **Trolley Transport (`XRTrolleyTileMover`, `TrolleyMoveButton`, `LiftButton`)**:
   - The old die is moved onto an industrial trolley at Tile 6 (`OldDie_MachineToTrolley`).
   - The operator triggers the trolley to move forward across tiles 0 to 6 (`XRTrolleyTileMover`).
   - When the trolley reaches **Tile 0**, it notifies `DieTransferManager.OnTrolleyReachedTile0()`, automatically changing interaction layers to prepare the die for overhead crane pickup.
4. **Crane & Table Transfer (`DieTransferManager`, `CraneHookMovement`, `CraneEngineMovement`, `AnimatorHelper`)**:
   - The overhead crane moves over the trolley (`OldDieOnTrolleyWaitingCrane`). When within `craneAttachDistance`, it automatically picks up the old die (`OldDieOnCrane`).
   - Moving the crane over the inspection table snaps the old die to `tableSocket`. This immediately activates the table's `dyeComponent` and attaches it to the crane (`DyeComponentOnCrane`).
5. **Air Gun Cleaning & Inspection (`AirGunController`)**:
   - Trainees grab the `AirGunController` and pull the VR trigger (>0.8) to blow compressed air onto the `dyeComponent` (`DyeComponentCleaning`).
   - Once clean, `DieTransferManager.OnAirGunCleaningComplete()` triggers the **Inspection UI**.
   - Trainees verify quality and press **YES** on the UI (`OnInspectionYes`), enabling `dyeComponentSocket` so the component can be lowered into its final machine position.
6. **Press Machine Operation (`DyePressController`, `DyeDefaultState`)**:
   - The operator approaches dual palm buttons (`dualButtonA` and `dualButtonB`) and a mode selector (`modeToggleButton`).
   - **INCH Mode**: Requires holding both dual palm buttons simultaneously within a `0.3s` window. The press jogs down/up continuously while held (`0° → 180° → 360°`). Releasing pauses the stroke mid-motion. Past `184°` on the return stroke, it finishes automatically.
   - **SINGLE Mode**: A single simultaneous dual-button tap triggers an automated full press stroke (`0° → 180° → 360°`).
   - On completion, `IsPushOn` is automatically reset to `false`, leaving the machine ready for immediate re-use without requiring dye removal.

---

## 2. Subsystem & Script Architecture Diagram

```mermaid
classDiagram
    class DieTransferManager {
        +DieProcessState currentState
        +Transform oldDie
        +Transform dyeComponent
        +LiftUp()
        +OnTrolleyReachedTile0()
        +OnAirGunCleaningComplete()
        +OnInspectionYes()
    }
    class DyePressController {
        +MachineMode currentMode
        +float CurrentDyeAngle
        +OnDualButtonAPressed()
        +OnDualButtonBPressed()
        +OnModeTogglePressed()
        +ScrubAnimatorToAngle()
    }
    class XRTrolleyTileMover {
        +int CurrentTileIndex
        +MoveTrolley()
        -MoveForward()
        -MoveBackward()
    }
    class AirGunController {
        +StartAir()
        +StopAir()
    }
    class BoltSocket {
        +bool IsExtracted
        +Action~BoltSocket~ OnBoltExtracted
    }
    class DyeCuttingComponent {
        +List~BoltSocket~ boltSockets
        +UnlockComponent()
    }
    class SafetyKitManager {
        +OnItemSelected(GameObject)
    }

    DieTransferManager <-- XRTrolleyTileMover : Notifies Tile 0 Reached
    DieTransferManager <-- AirGunController : Notifies Cleaning Complete
    DieTransferManager <--> AnimatorHelper : Controls Trolley/Lift Animations
    DyeCuttingComponent *-- BoltSocket : Listens to OnBoltExtracted
    DyePressController --> DieTransferManager : Disables Obstacles on Resocket
```

---

## 3. Module Breakdown & Script Reference

### 3.1 Safety & Entry Module

#### [SafetyKitManager.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/SafetyKitManager.cs)
- **Purpose**: Manages trainee entry qualification by checking that industrial safety equipment is equipped before accessing operational controls.
- **How It Works**: Listens for collisions or selection events from physical equipment objects tagged `Gloves`, `Helmet`, `Boots`, and `goggles`. When touched, it sets boolean flags (`glovesWorn`, `helmetWorn`, `bootsWorn`, `gogglesWorn`), plays equip audio (`itemEquipAudioClip`), and destroys the scene object. When all four flags are `true`, it disables `safetyWarning` and activates `menuUI`.
- **Key Methods**:
  - `OnItemSelected(GameObject item)`: Public callback wrapper that passes the object's `Collider` to `HandleClick()`.
  - `HandleClick(Collider col)`: Checks `col.tag`, sets the corresponding boolean flag, plays audio, destroys the collider, and evaluates if all four safety checks are met.

---

### 3.2 Die Disassembly & Bolt Extraction Module

#### [BoltSocket.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/BoltSocket.cs)
- **Purpose**: Handles realistic unscrewing and physical extraction of individual bolts when interacted with by a tool.
- **How It Works**: Uses an `XRSocketInteractor`. When an object tagged `toolTag` (`"WrenchTool"`) attaches (`OnToolAttached`), `Update()` begins phase 1 rotation (`rotationSpeed` up to `totalRotationNeeded = 720°`). Once rotated, phase 2 moves the bolt outward along `extractionDirection` by `extractionDistance` (`0.05m`). Once fully out, `FinalizeBoltRemoval()` fires `OnBoltExtracted` and disables the socket.
- **Key Methods & Properties**:
  - `IsExtracted (bool property)`: Returns whether `_fullyExtracted` is true.
  - `OnToolAttached(SelectEnterEventArgs args)` / `OnToolDetached(SelectExitEventArgs args)`: XRI listeners that toggle `_toolAttached` and control looping screwing audio.
  - `FinalizeBoltRemoval()`: Stops sounds, plays `boltRemovedSound`, disables `_socketInteractor`, and invokes `OnBoltExtracted?.Invoke(this)`.

#### [ToolSocket.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/ToolScoket.cs)
- **Purpose**: Enhanced, reusable variation of `BoltSocket` that supports multiple attachment/reset cycles.
- **How It Works**: Operates identically to `BoltSocket` during unscrewing and extraction. However, it exposes an `allowReuse` toggle and stores original local transforms (`_startLocalPos`, `_startLocalRot`). If re-engaged after extraction when `allowReuse` is `true`, `ResetBolt()` snaps the bolt back to its start transform and resets counters (`_rotationDone = 0`, `_extractionDone = 0`).
- **Key Methods & Properties**:
  - `ResetBolt()`: Restores `_startLocalPos` and `_startLocalRot`, clearing `_fullyExtracted` so the unscrewing process can repeat.
  - `OnBoltExtracted (Action<ToolSocket>)`: Event invoked when unscrewing and extraction complete.

#### [BoltNutSocket.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/Dye%20Reassambly/BoltNutSocket.cs)
- **Purpose**: Handles the reverse assembly process—screwing a loose bolt into a fixed nut socket during die reassembly.
- **How It Works**: When an `XRGrabInteractable` bolt is inserted into this `XRSocketInteractor`, `OnBoltInserted` disables the bolt's grab interactable, parents it to the nut socket, turns off colliders/physics, and runs `TightenBolt()`. This coroutine smoothly interpolates (`Mathf.SmoothStep`) the bolt along `travelAxis` into the nut by `travelDistance` while spinning it `totalRotations * 360°` around `rotationAxis`.
- **Key Methods & Properties**:
  - `TightenBolt(GameObject bolt) (IEnumerator)`: Executes the `tightenDuration` (`0.6s`) lerp of position and rotation before locking the socket and firing `OnBoltTightened`.
  - `ResetNut()`: Re-enables the socket and resets `_tightened` to `false`.

#### [ProgressiveSocketUnlocker.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/Dye%20Reassambly/ProgressiveSocketUnlocker.cs)
- **Purpose**: Controls multi-bolt locking/unlocking behavior for large parent grabbable assemblies (e.g., die frames or clamps).
- **How It Works**: Attached to a parent `XRGrabInteractable`. When socketed into a base station `requiredAttachCount` times (`OnSocketed`), `UnlockNuts()` activates all child `BoltNutSocket` objects (`nutSockets`). As the trainee tightens bolts into those nuts (`HandleBoltTightened`), it increments `_tightenedCount`. When all bolts are tightened, `DisableParentGrabbable()` locks down the parent component by disabling its `XRGrabInteractable` and colliders.
- **Key Methods & Properties**:
  - `UnlockNuts()`: Activates child `BoltNutSocket` GameObjects and subscribes to `OnBoltTightened`.
  - `DisableParentGrabbable()`: Disables the parent `XRGrabInteractable` and colliders, cementing the component in place.
  - `ResetProgress()` / `ForceUnlockNuts()`: Public APIs for simulation resets or debug overrides.

#### [DyeCuttingComponent.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/DyeCuttingComponent.cs)
- **Purpose**: Tracks all securing bolts on a dye cutting component and prevents grabbing until all bolts are removed.
- **How It Works**: At `Awake()`, it disables `componentGrabInteractable` and hides `grabbableHighlight`. It subscribes to `OnBoltExtracted` on every `BoltSocket` in `boltSockets`. As each bolt is removed (`HandleBoltExtracted`), it increments `_extractedCount`. When `_extractedCount >= boltSockets.Count`, `UnlockComponent()` re-enables `componentGrabInteractable`, displays `grabbableHighlight`, and plays `componentUnlockedSound`.
- **Key Methods**:
  - `HandleBoltExtracted(BoltSocket extractedBolt)`: Evaluates remaining bolts.
  - `UnlockComponent()`: Unlocks physical grab interactions and triggers visual/audio feedback.
  - `AutoFindBolts() (ContextMenu)`: Editor utility to auto-populate `boltSockets` from child objects.

#### [AutoSocketOnRelease.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/AutoSocketOnRelease.cs)
- **Purpose**: Utility helper that forces a released grab interactable to snap directly to a target socket on the next frame if released nearby.
- **How It Works**: Subscribes to `selectEntered` and `selectExited` on its `XRGrabInteractable`. On release (`OnRelease`), if `targetSocket` is assigned and empty (`!targetSocket.hasSelection`), it runs `AttachNextFrame()` to trigger `targetSocket.StartManualInteraction()`.

---

### 3.3 Trolley & Path Navigation Module

#### [XRTrolleyTileMover.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/Path-Navigator/XRTrolleyTileMover.cs)
- **Purpose**: Controls the industrial die transfer trolley, moving it along tile-based waypoints (`pathTiles` 0 through 6) to ferry heavy dies between the press machine and crane area.
- **How It Works**: `MoveTrolley()` triggers tile-by-tile movement along `pathParent`. On the forward trip (`MoveForward`), it steps from tile index `0` to `6` at `moveSpeed`. On the return trip (`MoveBackward`), it moves from tile index `6` back to `0` at `moveSpeed * returnSpeedMultiplier` while facing `returnRotationEuler`. When tile 0 is reached, it fires `dieTransferManager.OnTrolleyReachedTile0()` to alert the central state machine that the trolley is under the crane.
- **Key Methods & Properties**:
  - `CurrentTileIndex (int property)` / `IsMoving (bool property)`: Read-only state getters.
  - `MoveTrolley()`: Initiates forward or backward movement coroutines depending on `isReturning`.
  - `MoveToTile(int index, float speed, bool useFixedRotation) (IEnumerator)`: Interpolates position (`Vector3.MoveTowards`) and rotation (`Quaternion.Slerp`).

#### [XRTerminalTrolleyMover.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/Path-Navigator/XRTerminalTrolleyMover.cs)
- **Purpose**: Alternative path-following engine that supports stop points (`StopPoint` tags) and step-by-step navigation.
- **How It Works**: `MoveOneTile()` advances `currentIndex` exactly one node. `MoveAlongFullPath()` runs `MoveUntilNextStop()`, smoothly traversing nodes until encountering a node tagged `"StopPoint"`, where it pauses (`waitingAtStop = true`). Calling `MoveAlongFullPath()` again resumes motion until the next stop point or end of path.
- **Key Methods**:
  - `MoveOneTile()` / `MoveAlongFullPath()`: Public navigation triggers.
  - `MoveToNode(int index) (IEnumerator)`: Moves and rotates (`modelForwardOffsetY`) toward the node.

#### [TrolleyMoveButton.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/TrolleyMoveButton.cs) & [LiftButton.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/LiftButton.cs)
- **Purpose**: Lightweight UI/world button bridges.
- **How It Works**:
  - `TrolleyMoveButton`: Calls `trolleyMover.MoveTrolley()` when pressed.
  - `LiftButton`: Calls `dieTransferManager.LiftUp()` on `PressUp()` and `dieTransferManager.LiftDown()` on `PressDown()`.

---

### 3.4 Die Transfer State Machine & Crane Module

#### [DieTransferManager.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/DieTransferManager.cs)
- **Purpose**: The master state machine orchestrating the complex multi-stage movement of old dies and replacement components between the Press Machine (`machineSocket`), Trolley (`trolleySocket`), Table (`tableSocket`), and Crane (`craneSocket`).
- **How It Works**: Tracks `DieProcessState currentState` across 13 distinct phases (from `Idle` and `OldDieInMachine` through `DyeComponentInspection` and `OldDieInMachineAgain`).
  - **Auto-Attach Proximity Checks (`Update()`)**: When in states like `OldDieOnTrolleyWaitingCrane` or `DyeComponentOnCrane`, it calculates `Vector3.Distance(craneSocket.attachTransform.position, target.position)`. When within `craneAttachDistance` (`2.6m`), it automatically snaps the object to the crane (`ForceAttachToCrane`) and updates socket interaction layers (`InteractionLayerMask`).
  - **Socket Collision Overrides (`OnOldDieTouchedTable`, `OnOldDieTouchedTrolley`)**: When the crane brings an object to a station (`HoverEnterEventArgs`), it forces the crane to release (`ForceReleaseSocket`) and snaps the object to the station socket (`AttachDieToSocket`), advancing `currentState`.
- **Key Methods & Properties**:
  - `LiftUp()` / `LiftDown()`: Evaluates `currentState` and `trolleyMover.CurrentTileIndex`. When at tile 6 during `OldDieInMachine`, sets up handle-driven coroutine `OldDie_MachineToTrolley()`.
  - `OnTrolleyReachedTile0()`: Called when the trolley parks under the crane; enables physics/grab on `oldDie` and sets `craneSocket` layers to accept `"OLD-DYE"`.
  - `OnAirGunCleaningComplete()`: Advances state to `DyeComponentInspection` and activates `inspectionUI`.
  - `OnInspectionYes()`: Confirms quality inspection passed, sets state to `DyeComponentOnSocket`, and configures `dyeComponentSocket` to accept `"DYE-COMPONENT"`.
  - `ForceReleaseSocket(XRSocketInteractor socket)` / `AttachDieToSocket(Transform obj, XRSocketInteractor socket)` / `SetSocketLayer(XRSocketInteractor socket, string layerName)`: Low-level XRI manipulation helpers that manage selections and layer masks.

#### [DieProcessState.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/DieProcessState.cs)
- **Purpose**: Standalone definition reference for the `DieProcessState` enumeration states used across transfer logic.

#### [CraneHookMovement.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/CraneHookMovement.cs) & [CraneEngineMovement.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/CraneEngineMovement.cs)
- **Purpose**: Controls direct manual translation of the overhead crane bridge and hoist hook via control pendant buttons.
- **How It Works**:
  - `CraneHookMovement`: Translates along `Vector3.forward` (`UpButtonDown`) or `Vector3.back` (`DownButtonDown`) at `moveSpeed` in `Update()`.
  - `CraneEngineMovement`: Translates along `Vector3.forward` (`LeftButtonDown`) or `Vector3.back` (`RightButtonDown`) at `moveSpeed` in `Update()`.

#### [AnimatorHelper.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/AnimatorHelper.cs)
- **Purpose**: Bridge connecting Unity `Animator` parameters (`liftBoolName = "IsTrollyUp"`) with `DieTransferManager` mechanical actions.
- **How It Works**: `LiftUp()` and `LiftDown()` set animator booleans and simultaneously forward calls to `dieTransferManager.LiftUp()` / `LiftDown()`. `ToggleLift()` reads the current bool state and flips it.

---

### 3.5 Cleaning & Quality Inspection Module

#### [AirGunController.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/AirGunController.cs)
- **Purpose**: Simulates an industrial compressed air nozzle used to blow debris off cutting dies and components prior to installation.
- **How It Works**: Attached to an `XRGrabInteractable`. When grabbed (`OnGrab`), it verifies the interactor is allowed via `handInteractors`. In `Update()`, it reads `triggerValue.action.ReadValue<float>()`. If trigger `> 0.8f` and `!isPlaying`, it runs `StartAir()`. If trigger `< 0.2f`, it runs `StopAir()`.
- **Key Methods**:
  - `StartAir()`: Plays looping `airSprayClip`. On its first activation (`!cleaningDone`), it calls `dieTransferManager.OnAirGunCleaningComplete()` to alert the state machine that cleaning is finished.
  - `StopAir()`: Stops audio and sets `isPlaying = false`.
  - `IsHandInteractor(IXRSelectInteractor interactor)`: Validates that the grabbing interactor matches an allowed XR controller or hand interactor.

---

### 3.6 Press Machine Controller & Cycle Module

#### [DyePressController.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/Dye%20Machine/DyePressController.cs)
- **Purpose**: The primary controller for the Industrial Dye Press Machine, managing **INCH** and **SINGLE** cutting cycles, dual-button safety interlocks, and precise scrubbing of pusher/dye animation frames.
- **How It Works**:
  - **Dual-Button Safety Interlock**: Requires simultaneous pressing (`OnDualButtonAPressed`, `OnDualButtonBPressed`) of `dualButtonA` and `dualButtonB` within `simultaneousWindow = 0.3s`.
  - **Precise Angle Scrubbing (`ScrubAnimatorToAngle`)**: To eliminate animation drift and cross-fade errors, it directly calculates `_dyeAngle` (`0° to 360°`) and drives `pusherAnimator` and `dyeAnimator` using `Animator.Play(stateName, 0, normalizedTime)` followed immediately by `animator.speed = 0f`. `0°` = Up/Idle, `180°` = Bottom of stroke, `360°` = Return cycle complete.
  - **INCH Mode (`RunInchCycle`)**: Advances `_dyeAngle` (`180° / animationDuration deg/sec`) ONLY while both dual buttons are held (`_buttonAHeld && _buttonBHeld`). Releasing pauses the press instantly. Once past `184°` (`INCH_UP_AUTO_CONTINUE_ANGLE`) on the up-stroke, it auto-finishes.
  - **SINGLE Mode (`RunSingleCycle`)**: A single simultaneous dual-button press triggers an automated, uninterrupted `0° → 180° → 360°` stroke (`AnimateAngle`).
  - **Resocket & Obstacle Cleanup (`Update()`, `ProcessDyeResocketed`)**: When a die is placed (`OnDyeSocketed` or polled via `Vector3.Distance <= reattachDetectionDistance`), it disables external scripts listed in `obstaclesToDisableAfterReattach` (e.g., `DieTransferManager`) to ensure external `LateUpdate()` scripts do not fight the press animations.
- **Key Methods & Properties**:
  - `CurrentDyeAngle (float property)`: Live numeric angle (`0` to `360`).
  - `OnDualButtonAPressed()` / `OnDualButtonBPressed()`: Evaluates timestamp window and initiates cycles if `_state == MachineState.Idle`.
  - `OnModeTogglePressed()`: Flips `currentMode` between `MachineMode.Inch` and `MachineMode.Single` if the machine is idle.
  - `RunInchCycle() (IEnumerator)` / `RunSingleCycle() (IEnumerator)`: Coroutines managing angle increments, UI updates, and boolean triggers (`IsPushOn`, `IsDyeOn`).
  - `ScrubAnimatorToAngle(Animator anim, string downState, string upState, float angle)`: Maps `0-180°` to `downState` (`0.0 to 1.0`) and `180-360°` to `upState` (`0.0 to 1.0`) with `speed = 0`.
  - `UpdateDyeAnimatorFromSocket(SelectEnterEventArgs args)`: Dynamically assigns `dyeAnimator` to whatever dye object is placed in `dyeSocket` and disables root motion (`applyRootMotion = false`).

#### [DyeDefaultState.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/Dye%20Machine/DyeDefaultState.cs)
- **Purpose**: Utility script designed for new die objects to set default readiness parameters (`PARAM_IS_DYE_ON = true`) on `Start()`.

---

### 3.7 Cable, Wire Spool & Scaling Module

#### [HandheldWireSpool.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/Cable/HandheldWireSpool.cs)
- **Purpose**: Simulates an interactive hand-held wire/cable routing tool that generates permanent physical `LineRenderer` cable segments when snapped to wall clips (`WireClip`).
- **How It Works**: Draws a live preview line (`previewLine`) from `currentAnchor` to the hand position (`LateUpdate()`). When its trigger collider enters a `WireClip` (`OnTriggerEnter`), it checks that the clip hasn't been visited (`visitedClips.Contains(hitPoint)`) and is beyond `minDistanceToSnap`. If valid, it instantiates a new cable section GameObject with a `LineRenderer` and attaches `CableSegment.Setup()`.
- **Key Methods**:
  - `CreatePermanentCable(Vector3 startPos, Vector3 endPos, Transform startObj, Transform endObj)`: Spawns the persistent cable container and configures its materials and width.
  - `DetachAndDestroyCables()`: Clears all generated segments, clears `visitedClips`, and resets `currentAnchor` to `initialAnchor`.

#### [CableSegment.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/Cable/CableSegment.cs)
- **Purpose**: Maintains persistent visual connection of a generated cable segment between two anchor points.
- **How It Works**: In `LateUpdate()`, `UpdatePositions()` sets position `0` of the `LineRenderer` to `startPoint.position` and position `1` to `endPoint.position`, ensuring the cable stays attached even if anchors move.
- **Key Methods**:
  - `Setup(Vector3 start, Vector3 end, Transform startAnchor, Transform endAnchor, float slack, float width)`: Initializes anchor references and `LineRenderer` widths.

#### [WireClip.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/Cable/WireClip.cs)
- **Purpose**: Identifier component attached to anchor points to allow `HandheldWireSpool` to recognize valid snap targets during `OnTriggerEnter`.

#### [CableScaler.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Script/CableScaler.cs)
- **Purpose**: Provides real-time scale adjustment for cable structures via UI/world buttons.
- **How It Works**: In `Update()`, modifies `transform.localScale.x` by `scaleSpeed * Time.deltaTime` depending on `increaseScale` or `decreaseScale`, clamping between `0.1f` and `100f`.
- **Key Methods**:
  - `ScaleIncreaseDown()` / `ScaleIncreaseUp()` / `ScaleDecreaseDown()` / `ScaleDecreaseUp()`: Button press/release state setters.

---

### 3.8 System & Scene Utilities

#### [SetScene.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/SetScene.cs)
- **Purpose**: Scene transition controller.
- **Key Methods**: `SceneLoader(int id)` runs `SceneManager.LoadSceneAsync(id)`.

#### [Exit.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/Exit.cs)
- **Purpose**: Application exit handler.
- **Key Methods**: `Exiting()` runs `Application.Quit()`.

#### [UIAudioManagement.cs](file:///d:/Sarvagya%20XR/DYE-CUTTING/Assets/UIAudioManagement.cs)
- **Purpose**: Handles hover sound effects for interactive UI and world panels.
- **Key Methods**: Implements `IPointerEnterHandler.OnPointerEnter()` (plays or restarts `AudioSource`) and `IPointerExitHandler.OnPointerExit()` (stops audio).

---

## 4. Cross-Script Connection Matrix

| Source Script | Connected Target Script(s) | Mechanism / Interaction Type | Description |
| :--- | :--- | :--- | :--- |
| **`DieTransferManager`** | `XRTrolleyTileMover` | Direct Method Call (`trolleyMover.CurrentTileIndex`) | Verifies that trolley is at index `6` before enabling lift routines. |
| **`DieTransferManager`** | `AnimatorHelper` | Bidirectional Method/Event Sync | Coordinates trolley lift animation states (`IsTrollyUp`) during `LiftUp()`/`LiftDown()`. |
| **`XRTrolleyTileMover`** | `DieTransferManager` | Direct Event Call (`dieTransferManager.OnTrolleyReachedTile0()`) | Alerts central manager that trolley reached Tile 0, unlocking crane pickup layer (`"OLD-DYE"`). |
| **`AirGunController`** | `DieTransferManager` | Direct Method Call (`dieTransferManager.OnAirGunCleaningComplete()`) | Notifies manager when air spray cleaning finishes, unlocking the **Inspection UI**. |
| **`DyePressController`** | `DieTransferManager` | Behaviour Array Override (`obstaclesToDisableAfterReattach`) | Automatically disables `DieTransferManager` when die is socketed in press to prevent `LateUpdate()` transform fighting. |
| **`DyeCuttingComponent`** | `BoltSocket` | C# Event Subscription (`socket.OnBoltExtracted`) | Tracks extraction of all child bolts; unlocks component `XRGrabInteractable` when all are removed. |
| **`ProgressiveSocketUnlocker`** | `BoltNutSocket` | C# Event Subscription (`nut.OnBoltTightened`) | Tracks reassembly of all nuts; locks down parent `XRGrabInteractable` when all are tightened. |
| **`TrolleyMoveButton`** | `XRTrolleyTileMover` | Button OnClick / Direct Call (`trolleyMover.MoveTrolley()`) | Triggers forward/return movement coroutines along tile waypoints. |
| **`LiftButton`** | `DieTransferManager` | Button OnClick / Direct Call (`dieTransferManager.LiftUp()`) | Initiates die transfer sequences (`OldDie_MachineToTrolley` or `OldDie_TrolleyToMachine`). |
| **`AutoSocketOnRelease`** | `XRSocketInteractor` | XRI Manual Interaction (`targetSocket.StartManualInteraction()`) | Snaps released grab interactable directly to the target socket on the next frame. |
| **`HandheldWireSpool`** | `WireClip` & `CableSegment` | Physics Trigger (`OnTriggerEnter`) + Dynamic Component Addition | Detects clips during drag, instantiates persistent line objects, and attaches `CableSegment`. |
