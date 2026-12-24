# How to run Rock Band Recomp on Windows

You need Windows 10 or 11 (64-bit), a Vulkan 1.3 or Direct3D 12 GPU, and your own extracted Xbox 360 copy of Rock Band (USA, title ID `45410829`). The extracted game folder should contain both `default.xex` and a `gen` folder.

1. Extract the entire release ZIP into a folder you can write to. Keep the executables and DLLs together.
2. Install the **.NET 10 Desktop Runtime (Windows x64)** if it is missing. [Download it from Microsoft](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).
3. Open `RockBandLauncher.exe`. On the **Play** tab, choose **Game Folder…** and select the extracted folder containing `default.xex` and `gen`.
4. Use the **Controls** tab to set up your instrument, controller, or keyboard. Return to **Play** and launch the game.

To check achievements, open **Trophies** and choose **Load Trophies** after selecting your game folder.

If Vulkan fails to start, open **Settings** and change **Graphics Renderer** to **Direct3D 12 - Xenos**.

To launch directly from PowerShell, open it in the extracted release folder and run the command below with the path to your game folder.

```powershell
.\rockband1.exe --game_data_root="C:/Games/Rock Band (USA)/extracted"
```
