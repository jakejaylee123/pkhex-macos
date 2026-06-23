# PKHeX for macOS

A native macOS Pokémon save editor written in C# with **.NET for macOS** (AppKit),
targeting the **macOS 26 SDK** so the UI adopts Apple's **Liquid Glass** design
(glass toolbar, glass sidebar, glass cards, inspector). It is powered by
[**PKHeX.Core**](https://github.com/kwsch/PKHeX) (by Kaphotics), included here as a git
submodule, for all save-file parsing, editing, and checksum logic.

> This is an independent native front-end. It is **not** affiliated with the PKHeX project.

## What it does (v1)

- **Open** any PKHeX-supported save file (`File ▸ Open`, ⌘O).
- **Trainer panel** — view/edit Trainer Name, TID, SID, Gender, Money; see Game & Play Time.
- **Box / Party browser** — a 6-wide grid of real box **sprites** (bundled from PKHeX),
  with level and shiny badges; a glass source-list sidebar lists Trainer, Party, and every box.
- **Pokémon editor** (inspector) — edit Species, Nickname, Level, Nature, Ability, Held Item,
  Shiny, the four Moves, and all IVs/EVs. Edits update a working clone live (the sprite preview
  reacts immediately); **Apply Changes** commits it back into the save.
- **Save** (⌘S) / **Save As…** (⇧⌘S) — writes the file back with all checksums recalculated by
  PKHeX.Core.

## Requirements

These are already satisfied on the machine this was built on; listed for reproducibility.

| Component | Version used | Why |
|-----------|--------------|-----|
| macOS     | 26 (Tahoe)   | Liquid Glass runtime |
| Xcode     | 26           | macOS 26 SDK + native toolchain |
| .NET SDK  | 10 (`net10.0`) | matches PKHeX.Core's target framework |
| `macos` workload | `26.5.x` | `net10.0-macos` bindings against the macOS 26 SDK |

The `dotnet` on `PATH` may resolve to an older SDK; the build scripts pin the .NET 10 install
(`/opt/homebrew/opt/dotnet`) and point the build at Xcode via `DEVELOPER_DIR`, so no system-wide
`xcode-select` change is needed. See [`global.json`](global.json).

## Build & run

```bash
git clone --recurse-submodules <this-repo>
cd pkhex-macos

./build.sh      # builds src/PKHeXMac → .app bundle
./run.sh        # builds and launches the app
```

The app bundle is produced at
`src/PKHeXMac/bin/Debug/net10.0-macos/osx-arm64/PKHeX for macOS.app`.

You can also launch it pre-loading a save (handy from a terminal):

```bash
PKHEX_OPEN=/path/to/save ./run.sh
```

### Utility / test commands

The executable also exposes two headless commands (used for verification):

```bash
APP="src/PKHeXMac/bin/Debug/net10.0-macos/osx-arm64/PKHeX for macOS.app/Contents/MacOS/PKHeXMac"

# Create a fresh blank save for a concrete game version (e.g. B2, W, US, SW, SL):
"$APP" --make-blank B2 /tmp/blank.sav

# Round-trip self-test: load → write a shiny Pikachu to box 1 slot 1 → save → reload → verify:
"$APP" --selftest /tmp/blank.sav
```

## Project layout

```
external/PKHeX/                 PKHeX submodule (PKHeX.Core referenced from source)
src/PKHeXMac/
  Program.cs                    entry point (+ CLI dispatch)
  AppDelegate.cs                menu bar, window, Open/Save commands
  EditorState.cs                observable model: loaded SaveFile, navigation, selection, dirty
  SpriteProvider.cs             loads bundled box sprites by species/form/shiny
  Db.cs                         species/move/item/ability/nature name + dropdown helpers
  Cli.cs                        --make-blank / --selftest
  UI/
    Theme.cs                    Liquid Glass / material / form factories
    MainWindowController.cs     unified-toolbar window + sidebar|center|inspector split view
    SidebarViewController.cs    glass source-list navigation
    CenterViewController.cs     swaps trainer panel ↔ box/party grid
    BoxGridViewController.cs    the slot grid
    SlotView.cs                 one slot tile (sprite + level + shiny)
    TrainerViewController.cs    trainer fields
    DetailViewController.cs     the Pokémon editor (inspector)
    ComboField.cs               searchable combo box mapped to PKHeX ids
```

Sprites are bundled straight from the submodule
(`PKHeX.Drawing.PokeSprite/Resources/img/Big Pokemon Sprites` + `Big Shiny Sprites`) via
`BundleResource` entries in the `.csproj`; nothing is copied into this repo.

## Verification

`--selftest` passes across Gen 5 (Black/White/B2/W2): a save is loaded, a shiny Pikachu (Lv50,
Timid, 31 IVs, Thunderbolt) is written to box 1 slot 1, saved, reloaded from disk, and every
field — including the recalculated entity checksum — is confirmed. The GUI was smoke-tested
loading that save: it renders the box grid and resolves the shiny box sprite from the bundle.

## Scope & roadmap

v1 is a focused, real editor. Not yet implemented (good next steps):

- Drag-and-drop / cut-copy-paste between slots, and Pokémon import/export (`.pk*` files).
- Form / gender / ball / ability-patch / friendship / met-data editing; legality checks
  (PKHeX.Core's `LegalityAnalysis` is available).
- A proper "New Save" UI (the `--make-blank` logic already exists).
- Item bags, Pokédex, event flags, mystery gifts.

> Synthetic blank saves only round-trip for some generations (Gen 5 fully); real save files from
> any PKHeX-supported game open normally — that asymmetry is a property of the test fixtures,
> not the editor.

## License

PKHeX.Core is **GPL-3.0-or-later**. Because this app links it, the combined work is also
**GPL-3.0-or-later**. Pokémon is © Nintendo / Creatures / GAME FREAK; no game assets are
redistributed here beyond the sprite set that ships in the PKHeX repository.
