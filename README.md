<p align="center"><img src="banner.png" alt="DBDDlcExtractor" width="720"></p>

# DBDDlcExtractor

DBDDlcExtractor pulls a single DLC out of Dead by Daylight's game files: its killers, survivors, cosmetics and maps, together with everything they need to work. You get the files exactly as the game stores them, in the same folders, ready to look through or to use in your own projects.

It also works with other Unreal Engine games.

## What you get

- **One DLC, not the whole game.** Pick a chapter or a single character, and only the files that belong to it are saved.
- **Everything it uses, if you want it.** Sounds, icons and other files the DLC relies on can come along too.
- **Finds the DLCs for you.** Once the game is loaded, the list of DLC codenames fills itself, so you don't need to know folder names.
- **Old and new versions of the game.** Both the older layout and the newer one, where every character and cosmetic is its own add-on.
- **A Windows 11 look**, with light, dark and black themes and 18 languages.

## How to use it

1. Choose the game's **Paks** folder and its **engine version**.
2. For newer versions of the game, also choose a **mappings** file (`.usmap`). Older versions don't need one.
3. If the game files are encrypted, paste the **AES key**.
4. Press **Load archives**.
5. Pick a **DLC** from the list, or type a name, like `K10` for one killer or `S02` for every cosmetic of one survivor.
6. Choose how far to **follow references**: only the DLC's own files, the files they use directly, or everything they use.
7. Choose an **output folder** and press **Extract**.

Each DLC is saved in its own folder, with a `manifest.txt` listing what was saved and anything that couldn't be read.

The tool remembers your theme and language. Everything else starts fresh on every run.

## Building

Open `DBDDlcExtractor.sln` in Visual Studio with the .NET 10 SDK installed and build it. The look comes from LightWinUI3, kept in the `Libraries` folder.

To get the tool as one `DBDDlcExtractor.exe`, use **Publish** instead of Build: right-click the project, choose Publish and pick the `SingleFile` profile. The result lands in `bin\Publish` and needs the .NET 10 Desktop Runtime installed. The `SingleFileStandalone` profile carries .NET inside the exe, so it runs anywhere but is much larger.
