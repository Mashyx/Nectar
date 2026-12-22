# Nectar

**A desktop companion for achievement hunters.**

Nectar connects to your Steam account to bring your game library, achievement progress, and customizable achievement-bingo boards together in one place. It was created for the Achievement Hive Discord community.

## What you can do

- Browse and search your Steam library, filter for games with achievements, and sort your games.
- Open a game to see its achievements, unlock status, global unlock rates, and completion progress.
- Keep an eye on recent games and achievement progress from the Home page.
- Create 3x3, 4x4, or 5x5 bingo boards, or import boards shared by other players.
- Set categories and rules for board tiles, assign games, and let Nectar check your progress. Share boards as files or share codes.

## Get started

1. Launch Nectar and open **Settings**.
2. Get a [Steam Web API key](https://steamcommunity.com/dev/apikey). When Steam asks for a domain name, enter any name you like, such as `localhost`.
3. Paste your key and your Steam profile link, custom profile name, or SteamID64, then select **Save and connect**.
4. Make sure your Steam game details are public so Nectar can load your achievements.
5. Browse your library, open a game to explore its achievements, or create/import a bingo board.

Use the app's **Sync** action to refresh your library from Steam. Your API key and account settings are saved locally in your operating system's application-data folder. You can remove the connected account from **Settings**; your bingo boards are kept.

### How bingo works

Create a board and set a category and (optionally) a rule for each tile. Assign a game from your library to a tile. Nectar checks supported rules and tracks the game's achievements and playtime automatically. A tile is complete when its game meets the rule, all achievements are unlocked, and at least three hours have been played. Custom rules are for your own reference and can't be verified by Nectar.

## Run from source

A downloadable build is not available yet. We plan to publish one once development is complete. For now, you can run Nectar from source.

You need the **.NET 10 SDK**.

From the repository root, build and run the desktop app:

```powershell
dotnet build .\Nectar\Nectar.sln
dotnet run --project .\Nectar\Nectar.Application\Nectar.Application.csproj
```

## Community

Join the [Achievement Hive Discord server](https://discord.com/invite/pZkrUtrDk8) to meet other achievement hunters and share bingo boards.

## License

Nectar is distributed under the [GNU General Public License v3.0](LICENSE.txt).
