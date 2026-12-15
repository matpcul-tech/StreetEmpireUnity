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

- Full bleed plate. The boot scene shows a frame of the opening, and that frame drifts slowly. Eastside is not loaded behind the menu. The wordmark is a generated gold and orange texture at the top.
- Home with no saved profile shows a showcase portrait and Pick your shift. Rank and cash stay off that card. A saved profile shows that face, the role, rank, and cash, plus Daily Shift only when that role has goals for the day.
- Continue is the large button when a game save exists. New Game and Watch Opening are text links. SHIFTS is a full screen grid of the imported portraits. A tap previews the face, then START SHIFT wears that slug. Vendor, office, and elder sit under On the block and do not start a shift.
- Bottom tabs are HOME, SHIFTS, and ONLINE, each with a drawn icon. The active tab uses the accent fill. Type sizes come from MenuTheme.
- Room list from Unity Lobby after anonymous sign in. Each row is the lobby name plus player count and capacity when the service sent both. CREATE ROOM is the primary button. QUICK JOIN is secondary. An empty query says "No rooms yet, create one" next to a portrait. The client still does not call Edgegap. `RequestDeployment` stays a stub so the API token never ships in the player.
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
