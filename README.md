# CU: Just Enough Survivors (JES)
JES is a lightweight mod for the game “Casualties: Unknown”. It introduces 3 new types of survivors that players can encounter during their run, making the world environment more dynamic.

## What's new in v1.0.4?
Before v1.0.4, players could accidentally hit the survivor when clearing terrain:
<br>
<img width="426" height="240" alt="JESBefore3" src="https://github.com/user-attachments/assets/03c7c504-252d-4dcb-953e-778be274c5b0" />

Since v1.0.4, the survivor is attackable only when you put your mouse on them:
<br>
<img width="426" height="240" alt="JESAfter3" src="https://github.com/user-attachments/assets/300bd4e2-45bf-4b03-8e14-809272fe5fa8" />

## Main features
The game will replace corpses in the world with the newly added survivors, with each having a 1/3 chance of spawning. The 3 types of survivors are:
1. Injured
<br>
<img width="426" height="240" alt="JES-Injured-Demo" src="https://github.com/user-attachments/assets/42d96902-a155-4390-a730-00917449623a" />

2. Depressed
<br>
<img width="426" height="240" alt="JES-Depressed-Demo" src="https://github.com/user-attachments/assets/d06c58d9-cb5a-43f4-ba07-16c79da5404b" />

3. Camper
<br>
<img width="426" height="240" alt="JES-Camper-Demo" src="https://github.com/user-attachments/assets/601096c1-2a78-4c78-ae36-195fec10cbd4" />


Each survivor has different behaviour patterns and dialogues.

You can choose to help or ignore them. (Or take any other action you want)

Upon a successful rescue, the survivor will become a trader with higher initial reputation.

Here is the spawning mechanism for the survivors:

1. Locations where the game spawns corpses have a 1/4 chance of being a corpse, a 1/4 chance of being an injured survivor, a 1/4 chance of being a depressed survivor, and a 1/4 chance of being a camper, starting from layer 1.
2. Except for corpses, survivors will not spawn under the following circumstances:
   * 2.1. Inside a liquid
   * 2.2. Another alive survivor exists within a radius of 50 tiles.
   * 2.3. Special events. Spawned survivors will be replaced by corpses.
   * 2.4. Layer 9 or below

3. As the player descends to deeper layers, the chance of seeing an alive survivor decreases. 

## How to install the mod
### Prerequisites
- **BepInEx 5.4.x (`win_x64`)** (tested on `5.4.23.5` — do not use BepInEx 6, x86, or IL2CPP builds).

### Installation Steps
1. Download **BepInEx 5.4.x (`win_x64`)** and extract it into your *Casualties: Unknown* game folder (next to `CasualtiesUnknown.exe`).
2. Launch the game once and close it so BepInEx initializes `BepInEx/plugins/` and `BepInEx/config/`.
3. Download `JustEnoughSurvivors-v*.zip` from the **Releases** page and extract the `BepInEx` folder into your game root so you end up with:
   ```text
   BepInEx/
   └── plugins/
       └── JES/
           ├── JustEnoughSurvivors.dll
           └── lang/
               └── en.json
   ```
4. Launch the game again:
   - The config file is generated automatically at `BepInEx/config/com.jes.mod.cfg`.
   - You can verify the mod loaded by checking `BepInEx/LogOutput.log` for `Just Enough Survivors`.

## If you prefer to build the mod yourself…
### Requirements
- **.NET 8 SDK** (or compatible SDK targeting `netstandard2.1`).
- A local **Casualties: Unknown** installation with **BepInEx 5** installed (for the game and BepInEx reference assemblies).

### Build Steps
1. Clone or download this repository.
2. Build in `Release` configuration:
   ```sh
   # Using your game installation folder (omit -p:GameDir if using the default Steam path):
   dotnet build JustEnoughSurvivors.csproj -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Casualties Unknown"
   ```
3. Copy the compiled DLL and language file into your game folder:
   - `bin/Release/netstandard2.1/JustEnoughSurvivors.dll` → `<Game Folder>/BepInEx/plugins/JES/JustEnoughSurvivors.dll`
   - `lang/en.json` → `<Game Folder>/BepInEx/plugins/JES/lang/en.json`

## AI-Use disclosure
AI was used to assist with coding and refine customized dialogue. 
All assets are from the original game.
