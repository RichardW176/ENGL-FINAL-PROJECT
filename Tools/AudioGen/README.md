# Audio generator

All sound and music in *Clean Install* is placeholder audio synthesized by `AudioGen.cs`: one self-contained
C# program, no samples and no dependencies, with fixed seeds so every run writes identical files. It
produces the 82 WAVs in `Assets/Resources/Audio` (9 music loops, 4 ambience loops, 69 one-shots).

## Running it

From the project root:

```powershell
.\Tools\AudioGen\generate.cmd
```

`generate.cmd` compiles the source in memory with the C# compiler that ships with Windows, which avoids
Smart App Control blocking a locally built executable. On a machine with the .NET 10 SDK,
`dotnet run AudioGen.cs` from this folder does the same thing.

| Option | Effect |
| --- | --- |
| `--verify` | Write nothing; re-check the WAVs on disk (length, peak, loudness, loop seams) and print a table |
| `--only <text>` | Generate only the files whose name contains the text, for example `--only mus_home` |
| `--out <dir>` | Write somewhere other than `Assets/Resources/Audio` |

After adding a new file, run the import-settings builder so Unity treats it like the others
(loops compressed in memory, one-shots decompressed on load):

```powershell
.\Tools\Builders\build.ps1 Core Audio
```

## How the game uses the files

Clips are loaded by name through `AudioManager` (`Assets/Scripts/Core/AudioManager.cs`), for example
`Audio.Sfx("mirror_crack")` or `Audio.Music("mus_shore")`. A name with no matching file logs one warning
and plays nothing, so replacing a placeholder with real audio only takes dropping a file of the same name
into `Assets/Resources/Audio`.

Naming: `mus_*` music loops, `amb_*` ambience loops, `ui_*` interface sounds, `blip_*` the per-speaker
text blips, `step_<surface>_<n>` footsteps, everything else a one-shot named for the moment it plays.
