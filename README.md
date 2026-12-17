# Emoticon Paste

A Windows tray app for copying text emoticons and kaomoji. Press **Ctrl+Alt+E** from any app, search the 609 built-in faces, and click one to copy it. The picker hides so you can paste with **Ctrl+V**.

![Emoticon Paste showing the XP-style category sidebar and a grid of faces](docs/picker.png)

## Requirements

- **To run** — Windows 10 or 11 with .NET Framework 4.7.2 or later. The app uses WPF for the picker and Windows Forms for the tray icon.
- **To build** — 64-bit Windows, Windows PowerShell 5.1, MSBuild, and the **.NET Framework 4.7.2 targeting pack**. The targeting pack is available in the 4.7.2 Developer Pack or through Visual Studio Installer. A newer runtime alone does not provide those reference assemblies.

The app runs offline. It needs no NuGet packages, accounts, API keys, or environment settings.

## Build and run

1. Clone this repository or extract its ZIP archive. Open PowerShell in the folder containing `EmoticonPaste.csproj`.
2. If an earlier copy is running from this folder, right-click its smiley tray icon and choose **Exit** to release the executable.
3. Build the app and run the tests.

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
   ```

   Omit `-Test` to build only. The script invokes MSBuild from the Windows .NET Framework directory. To use a different installation, set `$env:EMOTICONPASTE_MSBUILD` to the full path of `MSBuild.exe` in your shell. [The environment template](.env.example) documents the optional override. No script automatically reads a `.env` file.

4. Launch the standalone executable in the project root.

   ```powershell
   .\EmoticonPaste.exe
   ```

   To start directly in the system tray, use `.\EmoticonPaste.exe --minimized`. Opening the executable normally again brings the existing picker forward.

## Using the picker

Try typing `shrug` and pressing **Enter** to copy `¯\_(ツ)_/¯`. Search works within the current folder. Choose **All Emoticons** to search across all 12 categories.

| Action | Control |
| --- | --- |
| Show or hide the picker | **Ctrl+Alt+E**. Change the letter in **Tools → Change shortcut**. |
| Focus search and browse results | **Ctrl+F**, then **↓** and the arrow keys |
| Copy a face | Click it or press **Enter** |
| Add or remove a favorite | Right-click the face or press **Ctrl+D** |
| Preview a random match | Choose **Random**, then **Enter** to copy |
| Clear search or hide the window | **Esc** |
| Keep the picker open after copying | Uncheck **Hide after copying** |
| Exit the app | **File → Exit** or **Exit** in the tray menu. The red **X** hides the picker. |

### Optional startup at sign-in

After building, run the following command from the repository root.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Enable-Startup.ps1
```

The script creates or updates **Emoticon Paste.lnk** in the current user's Startup folder. It points to the executable in this repository and passes `--minimized`. To disable it, press **Win+R**, enter `shell:startup`, and remove that shortcut. Run the script again if you move the project.

### Local data

The app writes the selected text to the Windows clipboard. It never reads clipboard contents. Favorites, the last 40 distinct picks, the shortcut, and the hide preference are stored in `%LOCALAPPDATA%\EmoticonPaste\settings.txt`. Use **Edit → Clear recent list** to remove recent picks. Fonts in the destination app can change how a face looks.

## Development

| Path | Purpose |
| --- | --- |
| [EmoticonPaste.csproj](EmoticonPaste.csproj) and [build.ps1](build.ps1) | MSBuild targets and PowerShell entry point |
| [src/Picker.cs](src/Picker.cs) | Global shortcut, window, tray, and clipboard behavior |
| [src/Window.xaml](src/Window.xaml), [src/TilePanel.cs](src/TilePanel.cs), [src/Art.cs](src/Art.cs) | Layout, virtualized grid, and vector icons |
| [src/Library.cs](src/Library.cs) and [src/Faces.tsv](src/Faces.tsv) | Catalog, search, and local settings |
| [tools/MakeIcon.cs](tools/MakeIcon.cs) | Generates the multi-size application icon at build time |
| [tests/Tests.cs](tests/Tests.cs) | Catalog, layout, search, clipboard, and persistence checks |
| [scripts/Enable-Startup.ps1](scripts/Enable-Startup.ps1) | Optional per-user sign-in shortcut |
| [docs/](docs/) | README screenshot |

The test runner uses a simulated clipboard and temporary settings. It writes rendered previews to `obj\Release\`. For a manual UI check, exit the regular app first and run `.\obj\Release\Tests.exe --interactive` after a test build.

To add a face, edit the UTF-8 catalog. Each entry has a name and the face separated by one tab. A line beginning with `#` starts a category and lists its search keywords after the tab. Keep face text unique. If you rename a featured entry, update the sampler in `Library.cs`. Rebuild to embed changes.

## Credits and license

The [Bytes emoticon thread](https://post.bytes.com/forum/topic/html-css/877284-all-text-emoticons-copy-and-paste) inspired the initial categories and selection.

Released under the [MIT License](LICENSE).
