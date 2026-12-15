# Menu and room list

Short layout notes for the phone title, the shift cards, and the online room list. One person should be able to keep this without a second art pass.

## What shipped menus have in common

Checked against public writeups of mobile battle royale lobbies, hero-collector home screens, and match browsers (June 2024 through June 2026):

- A full bleed plate behind the controls. Some games use key art. Others leave a live 3D character or city on the camera.
- One large primary button (START, PLAY, or QUICK PLAY).
- A mode or role row, often as cards.
- A player card with rank and a currency read from the account.
- A top bar for that currency.
- A small daily task panel, usually three lines.
- A news or event strip, often a rotating live-ops banner.
- Bottom tabs for home, characters, shop, and social.
- A room list with name, players, region, and ping, plus quick join and create.

## What this build uses

- Full bleed plate. The boot scene already shows a frame of the opening. The menu draws on top of that. If a mesh is already in front of the boot camera, the JPEG is skipped and the camera shows through. Eastside is not loaded behind the menu. Boot stays light so a crash report can appear before the city, and the phone does not pay for a second copy of the street.
- The existing shift cards stay: gradient plate, role accent bar, pay chip, rank badge, Crew emblem, and the reposed mid-shot portraits. A card tap spawns that shift. LOOK opens the body or crew list when the player wants a different one. Continue, New Game, and Watch Opening stay on Home.
- Player card and top cash read the saved profile only: per role rank, XP, and cash. Cloud Save fills that profile after a room join. Until then the local profile is the fallback. No file means the card says "No saved shift yet" and the cash figure is omitted.
- Daily Shift shows the three saved goals for that role when the saved day matches. Otherwise the panel says "No shift picked yet".
- Bottom tabs: HOME, SHIFTS, ONLINE.
- Room list from Unity Lobby after anonymous sign in. Each row is the lobby name plus player count and capacity when the service sent both. QUICK JOIN uses the existing join or create path. CREATE ROOM always creates. A row tap joins that lobby id. The client still does not call Edgegap. `RequestDeployment` stays a stub so the API token never ships in the player.
- Portrait and landscape both place the buttons inside `Screen.safeArea`. Colors live in `MenuTheme`. Positions live in `MenuShell`.

## What this build skips

- A shop, a premium currency, and plus buttons. There is no store.
- A rotating news or event banner. There is no live ops feed. Status text is only a real banner (connecting, an error, or the empty room line).
- Friend slots, squads, and a battle pass.
- Region and ping on a row. This client does not measure them, so the row does not print a number or a region name.
- New post effects. SSAO stays off on Ultra. No new lighting and no new key art.
- Fake player counts. Zero rooms after a successful query is the line "No rooms yet, create one". A failed query shows the error, not that line and not a made up 0/8.

## Files

- `Assets/Scripts/Sim/Jobs/MenuShell.cs` positions and the room and purse strings.
- `Assets/Scripts/Runtime/Boot/MenuTheme.cs` colors and the safe rect.
- `Assets/Scripts/Runtime/Boot/TitleScreen.cs` draws Home, the cards, and the room list.
- `Assets/Scripts/Multiplayer/MenuFeed.cs` reads the local profile and spawns a tapped shift.
- `Assets/Scripts/Multiplayer/OnlineFlow.cs` lists rooms before anyone joins.
