# Aion2Heal – AION 2 Healer Overlay

<p>
  <img src="./assets/Aion2Heal.png" alt="Aion2Heal" width="128">
</p>

<p>
  <a href="https://github.com/rassau/AION2HealerOverlay/releases">
    <img alt="Release" src="https://img.shields.io/github/v/release/rassau/AION2HealerOverlay?display_name=release">
  </a>
  <a href="./LICENSE.txt">
    <img alt="License: GPL-3.0" src="https://img.shields.io/badge/License-GPLv3-blue.svg">
  </a>
</p>

A real-time combat meter overlay for **AION 2**, with extra tools for healers: a group frame with fast HP bars, shields,
buffs, debuffs, distances and a boss-target alert; healing, damage-taken and aggro columns in the meter; fight graphs
that show every boss pull second by second; digital twins of players from the game's official website; and a rotation
explorer that works out what a Cleric's skill rotations are worth.

<img src="./assets/screenshots/meter.png" alt="The meter in a boss fight with its bars in class colours, numbered marks over the eleven buttons and fields of its title bar, and the ping, FPS and odyle energy in its bottom bar" width="486">

The meter's title bar is the overlay's navigation (the picture uses made-up character names):

1. Battle reset: ends the encounter and starts a fresh one
2. History: earlier encounters to look at, rename, export or import
3. Group frame on or off (in gold while on)
4. Skill monitor on or off
5. Fight graphs on or off
6. Hidden Cube finder on or off
7. Digital twin library (in gold while open)
8. The map; drag here to move the meter
9. Minimize
10. Fold the meter to its title and bottom bar
11. Close the overlay

Newer than the picture: the pet farming frame's button (a paw), the map frame's (a folded map), the PvP death recap's
(a tombstone), Players in sight's (radio waves: a dot between two pairs of arcs), the MVP frame's (a trophy), the
player recap's (a person with a tick), the centre line's (a vertical line between two arrows: it shows a thin vertical
line through the middle of the game's screen, on top of the game, the mouse going through it), Ludra's Trial's (a
square cut into nine), Next mechanic's (a numbered list), World bosses' (an alarm clock), Battle royale's (two crossed
swords) and the leader board's (a crown) follow 6; the player history's button (a book with a person) and the rotation
explorer's (a small tree) follow 7. The gear (the settings) and the hand, which the picture shows at the bottom bar's
left and right ends, now sit between 9 and 10, the gear first, as on every frame; the hand's old place holds the grip
that sets how wide the meter is and how tall it may grow (see "Meter" below).

It is a modified version of [**Aion2Flow**](https://github.com/cloris-chan/Aion2Flow) by cloris-chan and, like it,
licensed under the [GNU GPL v3](./LICENSE.txt). The meter itself and everything listed under "From Aion2Flow" below is
cloris-chan's work; this fork adds the healer features. It is not affiliated with or endorsed by the original project.

## What this fork adds

The pictures below use made-up character names.

### Group frame

<img src="./assets/screenshots/group-frame.png" alt="The group frame: four party members with HP bars, a shield, buffs and a debuff, the boss's target framed in red, distances and direction arrows" width="377">

Turned on under Settings → **Group frame**:

- You and your party with HP bars that update faster than the game's party window, shields, debuffs, and the buffs and
  HoTs you cast, each with the seconds it has left.
- Your party's names and classes from the moment you arrive, right after your group forms or you join one and are
  teleported (a dungeon, a battlefield); a member who comes into sight gets a row at once.
- Until the game sends a member's HP on the new map, their bar shows the HP last known, greyed ("–" when none is known;
  with Boss battles only until the map's first pull). A member whose position says they're on your map, in your copy of
  it, stays in the frame however long their HP doesn't change (one shown as "?" still goes after two minutes).
- Hover a member's HP bar for their combat power and gear score.
- A direction arrow (tipped up or down for members above or below you) and the distance to each member, coloured by
  adjustable range marks; whoever is out of range fades. **Direction arrows and distances** (Settings → General, also
  in this tab) shows or hides them together with those of the pet farming frame, the Hidden Cubes and Players in sight;
  on **Auto**, as on a new install, they show only while you play a Cleric or a Chanter, whose many heals and buffs
  give the overlay your position all the time (the game sends that of other classes only now and then).
- A red frame around whoever the boss is targeting, a warning when it's you, and an optional alert sound: a built-in
  one (the chime, a knock, a blip, a triple blip, a pling or one of two sonars) or your own clip, cut from any sound or
  video file.
- A violet frame around whoever has a debuff that a heal can remove; the debuff icons show every debuff. The game
  doesn't say which ones can be removed, so the overlay learns it from what the healers' skills do: a debuff one of
  them removed can be removed, one that's still there after Absolution, or after a Radiant Recovery or Recuperation
  that removed none, can't. A debuff it doesn't know yet turns the frame on too, until a heal has shown which it is.
  It starts with over 300 debuffs known from recorded fights. **Learn which debuffs can be removed** (Settings →
  General, also in this tab) turns the learning off; what it learned so far still counts.
- Deaths per boss fight, each member's class icon at the start of their HP bar, and a side (left, right or off) and an
  opacity for each part of a row; a grip under the HP bars sets how wide and how tall they are.
- A loot bag on the title line: green once your share of the boss is enough for its loot, yellow while your share so
  far would get you there at the kill, red while it wouldn't (3.5 % needed at first).

### Meter

- Bars across the whole row, each as long as the player's value in the sorted column against the top player's, in the
  colour of their class (**Bar colours** in Settings → **Visuals**: by class, or a colour for each player).
- Healing per second and total healing (with or without overhealing), damage taken, UHS (missing HP × seconds, counted
  for you, your party and your force while they're on your map), recovery time (UHS ÷ the damage taken while it counted)
  and aggro columns, with column headings that sort the meter with a click and a tooltip on every value. Drag a
  heading sideways onto another to move its column there, in the table and every boss fight; the order is kept. The
  aggro column shows by itself while you play a Gladiator or a Templar, the recovery time column while you play a Cleric.
- Every boss pull is its own fight: boss DPS, aggro (how long the boss targeted each player), a stagger gauge, an
  optional DPS check against a time limit and an optional **Sum** row that adds up its players, with the UHS, damage
  taken and recovery time of you and your party (Settings → **DPS meter**). A **pace line** on the boss's HP bar shows
  where his HP should be right now for him to die before his timer runs out and he enrages (the game's own timer, or
  your Boss time limit). The bar also tells when he'll die at the pace so far or, when you're too slow, how long he'll
  be enraged. Like the table, a fight lists no more rows than **Visible rows** and scrolls the rest.
- A right-click on a boss fight's title bar opens its **review**, for this pull or for all of that boss's pulls in the
  run (also those in other history entries): a table with the attacks of the boss and his adds down the side and the
  players across the top, each cell with the damage the player took from the attack and, in brackets, how often it killed
  them. So you see who needs help with what. The first rows are each player's DPS, DPS alive and time alive. **Switch
  sides** puts the players down the side instead. The cells are coloured by deaths or by damage: the redder, the closer to
  the player's highest value, or as a colour map from green over yellow to red, per player, per attack or over the whole
  table. The attacks have the names from the Next mechanic frame's list, your own included.
- Turn off **Dungeon overview** (Settings → **DPS meter**, shown at first) and the meter shows the boss fight going
  on, or the last one until the next pull, instead of the table of the whole map; a history entry shows its boss
  fight there too, and the bottom bar counts that boss fight (nothing before the map's first pull). The list of the
  map's boss fights under it has its own setting right below, **Boss fight list**; turn off both and only the boss
  fight shows.
- **Add overview sum row** (Settings → **DPS meter**, off at first) puts a **Sum** row at the bottom of the table that
  adds up everyone in it, every party of a force included, whatever the party settings below. Its UHS and recovery
  time are those of everyone whose UHS counted, not only you and your party's as the bottom bar's UHS\* and Rec.\*.
- In a force, which party each player is in: a small box with its number (1 to 4) before their class icon
  (**Party numbers**), each party's players together, the parties in the order of their sum of the sorted column
  (**Group rows by party**), and a **Sum** row under each party (**Add party sum rows**), in the table and every boss
  fight with two parties or more (Settings → **DPS meter**, all off at first). A party's **Sum** row, like the
  overview's, counts as a row for **Visible rows**. The game sends the numbers only when the force forms, so start the
  overlay before you form or join it; without them your party and the rest of your force are grouped without a number.
- A player's details show **Time alive** beside their name: how long they were alive in the entry or boss fight shown,
  in seconds and as a share of its time.
- How often each player died: a grave cross and the count beside their name, as in the group frame (**Deaths beside the
  name**, on at first), and a **Deaths** column that sorts the meter by it; a **Time alive** column (off at first) shows
  each player's seconds alive and their share of the time, as their details do (80 s (40%) in a 200 s fight), and a
  **DPS alive** column (off at first) their damage per second over that time alive, so a death doesn't pull it down
  (Settings → **DPS meter**).
- Each player's combat power and gear score: hover their name and class, or show the **CP** and **GS** columns (off at
  first), which sort the meter with a click like the others. A member of your party or force shows what their group
  data sent last, anyone else what they had when they last came into sight, and you what the game sends about you
  (your combat power at log-in and when it changes, your gear score with each map change).
- A right-click on a player's row opens their details in a frame of their own (**Open details in own frame**): it stays
  on that entry and player while the meter shows another, a live one keeps updating, and several can be open at once.
- A grip in the meter's bottom right corner (shown while the overlay has focus and the meter isn't folded) sets how
  wide the meter is and how tall it may grow. It can be as wide as you like, but never narrower than its title bar's
  buttons or its bottom bar need, or than its columns with a little room left for the names. Under a height set with
  the grip the table and the boss fights show as many rows as fit and scroll the rest, and **Visible rows** says that
  the grip sets them. A drag sideways leaves the height as it was, a drag up or down the width; a double-click on the
  grip makes both automatic again. **Direction** (Settings → **DPS meter**) lets the meter grow upward instead,
  keeping its bottom right corner, for a meter in a screen's bottom right corner; the grip then sits at the top left of
  its title bar (a drag to the left widens it to the left), and the meter never grows taller than the room above it,
  so its title bar stays on the screen (it shows fewer rows then).
- Training dummies get pulls too: your hits from the first until you pause (5 s by default) or for a fixed length, with
  your DPS second by second in the fight graphs and a personal best for each length (Settings → General).
- The bottom bar shows your ping, with what 99 % of the last 2 minutes' pings stayed at or below in brackets, the game's
  frames per second and your odyle energy as the game shows it. A click on the ping or the FPS opens its graph below
  the meter, both side by side if you like: the last hour's pings, or the last ten minutes' frame rate with its 1 % low,
  to scroll or drag through (Settings → **DPS meter** sets how often the FPS are measured, and the graphs' look).
- **Bottom bar** (Settings → **DPS meter**) picks which values the bottom bar shows, in the order of the meter's
  columns, all counted in what the bar counts: a boss fight you're in while it goes on, else the table, or with
  **Dungeon overview** off the boss fight shown in its place; the bar's DPS and time count the same. Your own values are
  as your row has them; Taken\*, UHS\* and Rec.\*, each right after its own, are you and your party's added up (not your
  force's), whatever the Statistics scope. Until you pick, UHS\* and Rec.\* show while the UHS and Rec. columns do. The
  meter grows wider when the bar needs the room.
- **Solo content DPS meter** (Settings → **DPS meter**): a table you fight alone shows a row for each of your skills
  instead of the players, ranked by DPS with a bar each: a dungeon you run alone, a boss you fight alone and every
  training dummy pull of yours, also in a group; in the overview, the boss fight section and the list, history entries
  too. A member of your party or force always brings the players back, another player only when the Statistics scope
  lists them and they did damage; live, a table waits until it has run 3 seconds. Its columns are the values your
  details show for each skill (DPS, Σ DMG, Σ Heal, Hit Count, Critical, Smite, Multi-Hit and Evade at first; a boss
  fight counts your damage on its boss), and a click on a row opens your details. **Always show Solo content DPS
  meter** shows your skills everywhere, also in a group. The bottom bar counts as before.
- Hovering over the odyle energy shows the rewards it pays for (40 odyle each, or your own price), the runs with
  premium (2 rewards per run) and the time to the next +15; the bottom bar can show either count instead
  (Settings → **DPS meter** → **Odyle energy**).
- Exporting, importing and renaming history entries, opacity sliders, and an eye that folds the meter away to its title
  and bottom bar.

<img src="./assets/screenshots/bottom-bar.png" alt="The meter's bottom bar with ping, frames per second and odyle energy, and below it the ping graph and the FPS graph with its 1 % low, side by side" width="730">

### Fight graphs

<img src="./assets/screenshots/fight-graphs.png" alt="Fight graphs of a boss kill: an overview of your own metrics, then healing, damage taken and missing HP per second for you and the party" width="812">

Turned on under Settings → **Fight graphs**:

- Every boss pull second by second: damage on the boss, healing, damage taken, missing HP (UHS), recovery time, aggro and
  stagger, each with you as an area, a sum line and your ping; the sum line adds up the players the meter's **Statistics
  scope** takes in (none with **Self**), for damage taken, UHS and recovery time always you and your party. A curve for
  each party member if you like, and deaths marked.
  An overview shows your own metrics together, and the curves can be smoothed.
- Personal bests for each boss and character: your best pull as a dotted line in every graph, and a banner when a pull
  beats it; folded, the frame's title line names the new bests.
- **Best runs** and **Stored runs** tabs, and a comparison of two to five stored runs, metric by metric.
- A grip in the frame's bottom right corner (shown while the overlay has focus and the frame isn't folded) sets how
  tall it is, the same on every tab and pull: what doesn't fit scrolls; a double-click on the grip makes the height
  automatic again. **Direction** (Settings → **Fight graphs**) lets it grow upward instead, keeping its bottom right
  corner, for fight graphs low on the screen; the grip then sits at the top left of its title line. Either way the
  frame stays on the screen, automatic height included: it ends at the bottom of the screen, above the taskbar (at
  its top, growing upward), and scrolls what doesn't fit.

### Digital twins

<img src="./assets/screenshots/twin-library.png" alt="The digital twin library: snapshots of looked-up characters with class, gear score and combat power" width="896">

<img src="./assets/screenshots/twin-comparison.png" alt="Three snapshots compared, with the differences to the reference in green and red" width="670">

The **digital twin library** opens with the people button in the meter's title bar:

- A player's character as the game's official website shows it: gear, Daevanion boards, skill levels (active skills,
  passive skills and stigmas) and stats, in the details' **Digital twin** tab. Look a player up with a click, or let the overlay look up your party members as they
  show up (**Digital twins** in Settings → **Digital twin library**, off at first).
- Every lookup is kept as a snapshot: mark favourites, give snapshots notes, or compare two to five side by side, with
  the differences to one of them. A lookup under way shows in the list with a progress bar.
- **Update myself** in the library looks your own character up again. With **Update myself on overlay start** ticked
  (off at first), the overlay does that by itself once each time it starts, as soon as it knows who you play.
- The library's gear opens its settings, among them **Pause between website calls**: how long the overlay waits before
  each call to the website, 0.7 s at first (a lookup then takes about a minute). A red line warns that a shorter pause
  raises the risk of being blocked by NCSOFT's website.
- Skill levels as the game sent them in a fight, in italics: on the **Digital twin** tab those of the fight shown, in
  the library those of your last boss fight with that player. The website lists one of a player's three skill setups,
  the fight the one they played: if it shows a stigma the website's setup doesn't use, the stigmas of the website's
  setup it didn't show count as 0. A stigma the game sent no level for gets a range from the specializations its hits
  show unlocked, such as 15–19 (20+ with four unlocked, open as the fifth's level isn't known). Turning off **Use last
  battle's skill levels** (on at first) brings the website's back.
- The group frame's buff tooltips give the numbers for the caster's skill level from their twin.

### Player history

The **player history** opens with the book button in the meter's title bar, right of the twin library's:

- Everyone you've been in a dungeon run with, in your party or your force. A run is one visit to a dungeon's map (the
  maps 600000–699999, the tiered instances, the Abyss Corridor and Nightmare), from your arrival until you arrive on
  another map or in a new copy of the same dungeon, teleports and wipes inside included, or until the game says the
  dungeon is cleared: then it ends there and is kept right away. Otherwise it's kept as you leave, with everyone who was
  in your party at any time of it, or else in your force; a run with no one else isn't kept. The history starts empty
  and records while the overlay runs.
- Each player with their class, name and server, when you last played together, the runs together, how many were
  cleared and the first line of your note; search by name or server. A click on a column's heading sorts the list by
  it (last played the newest first, as at first, runs and cleared the most first, the others from A), a second click
  the other way round; the order is kept for the next start.
- A click opens a player's page: when you first and last met, the runs together (cleared, in your party or only in your
  force), your note (kept when you click elsewhere) and every run with its dungeon, start, time (until it was cleared, in
  Nightmare and tiered dungeons until its last boss fell, or else until you left), result, the bosses killed of its
  boss fights and whether they were in your party or your force. **Forget this player** takes them out of the history.
- A run is cleared when the game says so, after a dungeon's last boss; in the tiered instances and Nightmare, which never
  say so, when its last boss fight ended in a kill.
- The **player recap** frame (the person with a tick in the meter's title bar) lists the players of your party and force
  right now whom you've been in a dungeon with before, your party first: server, class, runs together and cleared, the
  day you last played together and the first line of your note (all of it on hover). A click opens them in the player
  history; players you meet for the first time aren't listed. Below them, under **Join requests**, the same for players
  you've played with who ask to join your group finder listing, while the request is open. Turn off **Force members**
  or **Join requests** (Settings → **Player history**, both shown at first) and the recap leaves out your force's other
  parties or the join requests; your party is always listed.

### Rotation explorer

The **rotation explorer** opens with the tree button in the meter's title bar, right of the player history's:

- Lay out a rotation as a tree of your own skills on a time line, starting from its first skill (the root): click or
  drag skills onto the time line, set the delays between casts (measured gaps at first) and add back loops that repeat a
  stretch.
- Every skill in the tree shows two numbers: the DPS of repeating the path from the root to it and back for 1, 2, 3, 4,
  5 or 10 minutes (2 at first), and the damage of that path cast once, so branches side by side show which order is
  worth more. A skill still on cooldown when its turn comes is left out, with no damage and no time; a skill's hover
  counts what its loop left out and says why when that skill is left out of its path cast once.
- Your skill levels (set by hand, or from your fights or your digital twin) and the specializations you pick (the
  example's at first) count; marks can show where your buffs and the target's debuffs start and end (Settings →
  **Rotation explorer**, off at first), and rotations can be exported and imported as files.
- **Fit** (F) zooms and moves so the whole tree is in view, as far as the window allows: a tree wider than the window
  even at the farthest zoom shows its start, one with more branches than the window has room for shows the top ones, and
  the rest is a drag away.
- This first version is for the Cleric against a training dummy, with example stats from one Cleric's measurements,
  not yours: edit them in the panel on the left to match yours. MP isn't counted, and other players' buffs and debuffs
  can't be placed yet.

### Frames and navigation

- The meter's title bar (pictured at the top) turns the group frame, the skill monitor, the fight graphs, the Hidden
  Cubes, the pet farming frame, the map frame, the PvP death recap, Players in sight, the MVP frame, the player recap,
  Ludra's Trial, Next mechanic, World bosses, Battle royale and the leader board on or off, and opens the digital twin
  library, the player history and the rotation explorer.
- Each of those features has a switch at the top of its settings tab, **Enabled** or **Disabled** (the player
  history's covers the player recap too, battle royale's the leader board; the meter has none). Disabled, its button
  leaves the title bar and it closes, it does no work in the background, scenes, workflows and the tutorial leave it
  alone, and its tab shows only the switch; its settings stay for when you enable it again. A new install starts with
  the skill monitor, the PvP death recap, Players in sight, the MVP frame, the twin library and the rotation explorer
  disabled, and the map on **Auto**: enabled while you play a Cleric or a Chanter (until the overlay knows your class,
  the one you played last). An update keeps everything enabled.
- Every frame has an eye that minimizes it to its title line, a cross that turns it off, left of the eye a hand that
  switches whether it takes clicks while the game has focus (**Clickable without focus**) and left of the hand a gear
  that opens its tab of the settings (the player recap's and the player history's open the one tab they share, and so
  do Battle royale's and the leader board's); the meter has its gear and hand there too. With **Title line always
  clickable** (on for the meter at first) a frame's title line takes clicks then anyway, to give the overlay focus.
  Ludra's Trial, Next mechanic, World bosses, Battle royale and the leader board have no hand and neither of these two
  settings: they never take clicks while the game has focus. A click on the title line minimizes the frame while the
  overlay has focus, and a shortcut minimizes all of them at once and hides the meter; pressed again, it brings them
  all back (Settings → **Hotkeys**).
- **Add server postfixes** (Settings → **General**, off at first) shows a player's server behind their name, such as
  Name[SIE], for everyone who isn't on yours. Each frame that shows player names can have it otherwise, in its tab.
- **Scenes** keep which frames are open, folded or closed, where they sit and where they take clicks, each with a
  shortcut of its own if you like and **Overwrite** to save the frames as they are now into it; **Workflows** apply a
  scene when a boss fight starts or ends (not for boss fights in PvP areas, unless you untick **Not in PvP areas**),
  when you enter a dungeon (the Abyss Corridor too), when you enter or leave a PvP area (the Abyss, the Abyss Outland,
  an arena or a battlefield), or when you enter or leave the battle royale map, the Abyss Outland (Settings →
  **Scenes** and **Workflows**). A scene can close the meter too, which hides it while the overlay runs on (as Settings
  → **DPS meter** → **DPS meter shown** does), so one scene can clear the screen and another, by its shortcut or a
  workflow, bring everything back. The meter shows again whenever the overlay starts, and when you start the overlay
  again while it runs. Scenes leave Ludra's Trial, Next mechanic, World bosses, Battle royale and the leader board as
  they are, so that none turns them off just when you need them.
- The skill monitor frames a skill in violet while its debuff is on your target, with the time it has left; in its
  settings, hovering a skill shows what it does.
- A **tutorial** shows the overlay with a made-up fight: the "?" in the meter's title bar starts it, later Settings →
  General → **Start the tutorial**.
- An experimental **Hidden Cube** finder in a frame of its own: the cubes the server announces, with the distance and
  a direction arrow, and a sound for a new one if you like (the blip at first, or any other alert sound). Large
  Hidden Cubes say so on their line, get a larger gold diamond on the map and a sound of their own (the triple blip at
  first). A cube's whole line shows faded once it's out of your range, as it may be taken unseen then.
- A **Pet farming** frame (the paw in the meter's title bar): each pet whose count went up from your own or your
  group's loot in the time you set (the last 5 minutes at first, at most an hour; up to 16 pets, or as few as you set:
  those whose count rose last), with the creature that gave its last point and its count towards the next level (to 5,
  25 and 75, then max), and the distance and a direction arrow to the nearest creature in sight whose loot counts for
  it, right or left of the name as you like. What chests and the like give still counts towards the levels but brings
  no pet in. A sound if you turn it on (the Pling at first, or any other alert sound) when such a creature comes into
  sight while none was.
- A **Map** frame (the folded map in the meter's title bar) to lay over the game's minimap: a gold ring round each
  creature in sight whose loot counts for a pet the pet farming frame lists, and a gold diamond on each Hidden Cube,
  with a green arrow up or a red one down beside it when the cube lies above or below you (both faded while the cube is
  out of your range). Enemy players in sight show as their class's icon in red on a small dark disc, your party and
  force in green with a blue ring round the icon, and other players of your side in green if you like, with the same
  arrows when they stand more than 3 m above or below you and, if you like, their Abyss rank in short on the icon, such
  as G, 3★ or 6 (below it, above, beside or on it, as you set; in gold for an enemy of a rank Players in sight alerts
  you of; in the Abyss Outland 12 (18) instead: their level in the match and their gear points); a player of your
  legion gets a green ring round the icon (unless you turn those off; your party and force keep the blue one); never
  anyone in stealth (Settings → **Map**, also the size of the icons, the diamonds and the arrows, and how wide the
  pets' gold rings and the players' green, blue and red rings are). With more players around than **Players shown**
  (50 at first, 5 to 300), only the highest-ranked show (in the Abyss Outland those of the highest level); enemies
  whose last aimed skill went at you, your party and force and your legion's allies are never left out, drawn over the
  others, the first named on top. With **Lowest HP on top** (on at first while you play a Cleric) your party is drawn
  by HP instead, the lowest on top, over the rest of your force; a party member below the **Low HP ring** share of
  their HP (50 % at first) has a red ring that pulses instead of the blue one. With **Boss battles only** both go by
  HP during boss fights only, as HP is recorded only then.
  At Ludra's Trial, when Eternal Ludra splits the floor into 36 squares, the map shows the one safe square in green in
  its true size, with an arrow from you to it, and thin outlines of the others.
  Point at a player's icon to see their name, as Players in sight names them.
  **Calibrate** rings every monster in sight that the minimap shows a dot for (not the level-1 critters such as the
  Shadow Spiders), to line the frame up with the minimap's white dots, and shows a zoom and a stretch left-right and
  up-down for the minimap's scale; place, size, zoom and stretch are kept. **Fit to minimap** under them does all of
  that in one click: with the frame roughly over the minimap at about its size, it reads the screen there once (the
  frame left out, nothing kept or sent), lays the frame over the minimap's map area and measures the zoom on the dots
  of four or more monsters spread round you, or else takes the minimap's default of 299 m. Dungeons keep a zoom of
  their own, as their minimap shows less: 200 m across at first, Fit's default there too, switched as you enter or
  leave one. While the overlay has focus its title line and corner grip sit on a dark backdrop and its edge shows; the
  map itself stays see-through. It needs your own position, which the game sends with your own auras (all the time for
  a Cleric with Light of Protection) and, for every class, now and then otherwise: when a monster or player aims a
  skill at you, when the game stops or moves you, and at each map change.
- A **PvP death recap** (the tombstone in the meter's title bar): after you die, the players who took the most of your
  HP (3 at first, 1 to 5), each with their class, name, share of the damage you took, their skills that did you the
  most damage (5 at first, 1 to 10) and the debuffs they put on you, which explain themselves on hover; on top, how long
  you lasted from their first hit, and under them all the damage counted, NPCs' too. It counts the hits on you since
  your HP was last full (at most 60 seconds) or, as you set under **Damage counted**, those of the last 10, 20, 30 or 60
  seconds, never from before your last respawn; each hit only up to the HP you had left, so overkill and hits after your
  death are left out. It shows until 30 seconds after you respawn (10 to 60 as you set). With **Boss battles only** on,
  it works only during boss fights.
- **Players in sight** (the radio waves in the meter's title bar): the players the game shows you in sight, enemies on
  top and allies below (your party and force left out at first), as many as you set (10 enemies and 5 allies at first,
  up to 30 each), each with their class icon, name, Abyss rank, combat power, share of the damage you took and
  distance (it needs your own position, as the map does), and a direction arrow if you like. A click on a column's
  head sorts by it, a second click the other way round; the highest rank first at first. The bar behind a line
  compares the players' damage on you, full for whoever did you the most, and a line at the bottom adds up all the
  damage you took, counted as the PvP death recap's **Damage counted** says. A red frame round an enemy's line: their
  last aimed skill went at you; such an enemy is always listed, up to the number you set, in place of the last listed
  enemy whose skill didn't. A sound and a line at the top of the frame when an enemy of high rank comes into sight (3★
  Officer and up at first; their rank shows in gold), and when an enemy you could see goes into stealth (their class
  only, never where). Players in stealth are never listed or drawn, and the overlay never follows them. In PvP areas
  such as the Abyss the game says each player's side; elsewhere a player counts as an enemy by their faction or once
  they fought you or your group (in battlefields too, though their teams can mix factions, so it can be wrong both
  ways there). The rank names are our reading of the game's data and not confirmed yet. In the Abyss Outland everyone
  is an enemy, none of them sets off the alert, behind the name stands how many players they've killed in the match (a
  click on its head sorts by it), and the columns for rank and combat power have the player's level in the match, with
  their gear points in brackets, and their six gear slots instead: weapon, guard, helm, breastplate, greaves and
  boots, each in the colour of the piece in it, faint while it's empty. A green piece counts 2 points, a blue one 3
  and a yellow one 4, so 24 at most.
- An **MVP** frame (the trophy in the meter's title bar): after each boss fight with you or your party or force in it,
  who of you took the least damage, dealt the most, made the most perfect dodges and traveled the farthest, first place
  large and the next two below, each with their character picture from the game's official website (their class icon
  without one). The damage is the meter's for that fight; the distance comes from the positions the game sends, so it
  reads short for classes with few auras.
- A frame for **Ludra's Trial** (the square cut into nine in the meter's title bar), off at first: once on, it comes up
  by itself when Eternal Ludra splits the floor into 36 squares and shows them from above, north up like the minimap: the
  safe one in green, you as a white dot and a line from you to it (dot and line faded while your position is a few
  seconds old, left out while it isn't known). The safe square is filled in while it protects you, which it does only
  once one of the trial's waves (about 4, 8, 11 and 15 seconds in) has hit it with someone standing on it. The frame goes
  when the squares do and works without the map frame. Between the trials nothing of it shows while the game has focus;
  while the overlay has focus it shows an empty floor to drag into place and to size by its bottom right corner or with
  **Size** (Settings → **Ludra's Trial**, its opacity too). Folded with its eye it still comes up.
- A **Next mechanic** frame (the numbered list in the meter's title bar), off at first: in a boss fight it tells what the
  boss is casting, in gold and with the time until it lands (the server announces the cast, so that's certain), and
  between his casts what comes next, worked out from recorded fights, as most bosses go by a script: in white it's
  usually right, dimmed and with a question mark it's only a guess. The rows below tell what follows, or what else it
  may be, and what landed last, with the damage its hits did to you. A boss the overlay has no recorded fight of shows
  what he casts, and what comes next from your second pull on, until you close the overlay. The game calls most of its
  bosses' attacks just "Attack", so most names are ours: the attack, then, after a colon, what to do about it, such as
  "Stomp: jump twice". One without a name goes by its number, such as "Attack 1606140", the same in every run until a game
  update changes it. Between the fights, and in them while it's folded, nothing of the frame shows while the game has
  focus; while the overlay has focus it shows an empty body to drag into place. Settings → **Next mechanic** has its scale
  and opacity; with **Show what comes next** off there, the frame tells only what's certain: what the boss is casting and
  what landed last; with **Show only what to do** on, it shows just "jump twice" of a name, except for what landed last.
  The list below, by kind of dungeon (Expedition, Transcendence, Sanctuary), dungeon and kill order, picks for each boss
  which attacks the frame shows and counts down to, and lets you rename them. New bosses and attacks join it as you meet
  them, and **Export** and **Import** pass your names and ticks on to others.
- A **World bosses** frame (the alarm clock in the meter's title bar), off at first: when the world bosses come back.
  Settings → **World bosses** lists the 24 of your side's home map (Altgard for Asmodians, Verteron for Elyos; both
  are listed until you've been on yours) and those of the lower and the Middle Abyss, each with its spawn time by your
  PC's clock, the time left and two ticks. **Notify**: some minutes before the boss comes (1 to 60, 5 at first) it
  shows in the frame in gold, with a sound of your choice, and in green once it's up, until it's killed, or for a few
  minutes if you aren't on its map. A second reminder with its own time, sound and volume follows shortly before the
  boss comes (1 minute and the clean sonar at first). **Always**: it's in the frame all the time. The next three
  bosses to come on your home map are in it all the time too, ticked or not, numbered in the order they come, in gold
  if you ticked them and in white if not (**Show the next 3 bosses**, on at first). The times come from the game
  itself, to the second (the overlay asks no website), but only while you're on the bosses' map (the map window
  needn't be open); the overlay keeps them when you leave and for its next start. Once a boss has come without you
  there, the game hasn't told its next time: for those that take 6 hours or longer the overlay works it out, for those
  with 4 hours about 12 hours ahead, marked ≈ and usually right to a few minutes, as they're killed soon after they
  come; the others show a dash and don't count for the next three. After the weekly maintenance the home map's are all
  up and their times start anew: they show a dash until you're there again. The Abyss's bosses come at fixed times
  that go by the artifact siege, which the overlay knows once you've opened the Abyss's entry window. Three events
  stand in the same list: the Shugo Festival, which opens at every full hour, the Abyss Outland, which opens every
  half hour from 11:10 to 13:40 and from 20:10 to 23:40 server time, and the Dimensional Invasion, which opens at half
  past, but not in every hour. The game only tells at that moment whether an invasion opens and which of the three it
  is, so its notice comes then, and it has no time before. You can join each for 3 minutes. Below its lines the frame
  has a map of your side's home map with its 24 bosses: the next three with a ring and their number before the time
  left, gold if you ticked them and white if not, any other boss you ticked in gold with its time, those that are up
  in green, the rest faint. Under it are the teleport points nearest to the three, each with the number it has in the
  game and, in brackets, how far the boss is from it in a straight line on the map and in which direction: 250 m NE is
  250 m to the north-east, north being up there. With **Show the next 3 bosses** off, only the next boss you ticked
  (of all, while none is ticked) has a ring, in gold, the others you ticked are white, green while they're up, and
  under the map are the next one's name and teleport point. The map opens with the game's own map window and closes
  about a second after it. The overlay goes by what the game sends for that window, not by the key, so typing in the
  chat doesn't open it; in the city the game sends nothing for it. The settings can show the map always or never
  instead, and size it. While the overlay has focus the map shows too, and a dot's hover text tells that boss's name,
  time and teleport point. There's no map until the game has told your home map's times. With neither a boss nor the
  map in it, nothing of the frame shows while the game has focus. The frame is as wide as its text or its map, and its
  bottom right corner sizes it.
- A **Battle royale** frame (the two crossed swords in the meter's title bar), off at first, for the Abyss Outland: it
  comes up by itself in the waiting room, with the time until the match begins, and then tells the phase, how many
  players are left and what comes next on each of the three levels, with the time until then: it opens, its poison
  begins, the poison gets stronger. It counts down to the elite monsters too. The level you're on is highlighted. From
  half a minute before the poison comes to it the frame is gold (the highlight and the gold need your own position, as
  the map does); in the poison it's red, with the HP it takes from you each second. At the bottom are your level and
  your gear's points, and your place once you're out. The game tells the phase and the poison that's there; the times
  ahead come from seven recorded matches, two of them to the end, which all kept to the same timetable (when the
  poison comes to the upper level is worked out from the game's warnings).
- A **Leader board** (the crown in the meter's title bar), off at first, for the Abyss Outland too: everyone who has
  killed someone in the match, the most kills first, each with their class icon and level and dimmed with a gravestone
  once they're out, as the game announces the kills in its top right corner. Your own line is highlighted. It lists as
  many as you set (10 at first, 1 to 30), and you below them if you've killed someone and aren't among them.

### Game data and languages

- Skill, NPC, boss and map data from the Steam client, so more bosses count as bosses, those of the Abyssal Forge: Ludra
  raid included.
- A German interface, with the game's German names.

Every change is listed in the [changelog](./CHANGELOG.md).

## From Aion2Flow

- Live DPS and total-damage ranking with animated contribution bars.
- Configurable player scope: self, party, force, or everyone in the encounter.
- A meter that records all fights or boss battles only (**Settings → DPS meter → Meter records**), with boss HP and
  damage-share displays when the required data is available.
- Combatant details with outgoing/incoming views, target/source filters, and per-skill damage, healing, shield, and
  shield-absorption breakdowns.
- In-session history of recent encounters, with archived result browsing and experimental timeline playback.
- Capture status and game round-trip latency shown directly on the overlay.
- Click-through for the meter, letting the mouse through to the game (reworked in this fork as
  **Clickable without focus**), and configurable global shortcuts, such as battle reset.
- A skill monitor for your buffs and cooldowns.
- English, Korean and Traditional Chinese interface (the Chinese one shows the game's English names: the Steam client's
  data has no Chinese ones).

## Requirements

- Windows x64.
- The current AION 2 client.
- Administrator approval when the overlay starts. This is required for its bundled WinDivert capture driver.

Releases need no separate .NET installation. Npcap and WinPcap are not required.

## Download

[**Download the latest portable ZIP**](https://github.com/rassau/AION2HealerOverlay/releases/latest/download/Aion2Heal-stable-Portable.zip) ·
[**Patch notes**](./CHANGELOG.md)

Other release files and the version history are on [GitHub Releases](https://github.com/rassau/AION2HealerOverlay/releases).

## Getting Started

1. Download the portable ZIP and unpack it into a folder of its own.
2. Launch `Aion2Heal.exe` and accept the Windows administrator prompt. It starts the newest installed version, which is
   kept in the `current` folder.
3. Start AION 2. The overlay waits for `Aion2.exe`, detects the active game connection, and begins updating when combat
   data arrives.
4. If no data appears, check the three status indicators at the bottom of the overlay: capture driver, game port, and
   battle connection.

## Updates

In Settings → **System**:

- **Update now** checks this project's GitHub Releases, downloads a newer version and restarts into it.
- **Update automatically** (off by default): when on, the overlay checks and downloads at every start and installs the
  update when you close it.

Your settings and alert sounds stay as they are. The patch notes of every version are in Settings → **System** too,
from 1.0.75 on with a short version first.

## Using the Overlay

- Drag the title area to move the overlay; a click on it while the overlay has focus, or the eye on its right, folds the
  meter away to its title and bottom bar.
- Use the reset button or your configured global shortcut to end the current encounter and start a fresh one.
- Select a combatant to open detailed outgoing/incoming statistics and skill breakdowns.
- Open **Settings** (the gear in the meter's title bar) for a window with tabs down the left for general settings, the
  hotkeys, scenes, workflows, every frame's scale and opacity (the map frame has no scale, Ludra's Trial a size
  instead) and where it takes clicks while the game has focus, sounds and the system (packet recording, updates, patch
  notes), and beside them the **Frames** column with a tab for each frame and window: the meter, the group frame, the
  skill monitor, the fight graphs, the Hidden Cubes, the pet farming frame, the map frame, the PvP death recap,
  Players in sight, the MVP frame, Ludra's Trial, Next mechanic, World bosses, Battle royale (with the leader board),
  the digital twin library, the player history (with the player recap) and the rotation explorer. A frame's own gear
  opens its tab, and every setting explains itself on hover.
- Settings → **Visuals** → **Font** shows the font in use and a search for another among those installed in Windows:
  click into it to see all of them, each name in its own font, or type a part of a name, such as Luc for all Lucida
  fonts. The one you pick is that of every text in the overlay, also on the maps and in the graphs, and changes at
  once; the list stays open so that you can try more than one. A font wider than Segoe UI, the overlay's own, is drawn
  a little smaller, so that it fits. **Font size** below it makes every text smaller, down to half its size, and every
  frame with them, as far as its maps, graphs and buttons let it. Each frame's own size, its **Scale**, stays as you
  set it.
- The hand in the meter's title bar, left of the eye, shown while the overlay has focus, switches **Clickable without
  focus**. With a hand (the default) the meter takes clicks while the game has focus; crossed out, the mouse goes
  through it to the game then, except over its title bar while **Title line always clickable** is on (the default;
  Settings → **Visuals** or **DPS meter**): a click there gives the overlay focus. A shortcut switches the hand's
  setting too (Settings → **Hotkeys**), and Settings → **General** has it for every frame with a hand.
- Open **History** to inspect, export or import an encounter. Its play button opens the experimental timeline playback.

Encounter history is kept in memory while the overlay runs; export an entry to keep it (a `.aion2heal` file; exports
from before the rename, `.aion2flow`, import too).

## Safety and Data

The overlay analyzes game network traffic locally.

- It does not modify game files.
- It does not inject into the game process.
- It does not read game memory.
- It counts the game's frames per second from the report Windows gives of every frame a program shows (Event Tracing
  for Windows, as the Xbox Game Bar does), without touching the game.
- It connects to this project's GitHub Releases only to look for updates: with **Update now**, or at start with
  **Update automatically** on.
- It connects to the game's official character website (aion2.plaync.com) only for digital twins: when you look a
  player up, for your party members with **Digital twins** on (Settings → **Digital twin library**), or for yourself
  once each time the overlay starts with **Update myself on overlay start** ticked.
- It loads character pictures from the game's official website (profileimg.plaync.com) for the MVP frame: once per
  session for you and each party and force member, only while that frame is on or one of your scenes shows it, and
  none with **Pictures from the official website** off (Settings → **MVP**).
- It keeps the player history (the players you've been in dungeon runs with, the runs and your notes) in
  player-history.json next to its settings, on your PC only.

## Build from Source

Building, testing, or publishing from source requires the .NET 10 SDK; publishing (a Native AOT Windows x64 build) also
needs the Visual Studio C++ build tools.

```powershell
dotnet build Aion2Flow.slnx -c Release
dotnet test --solution Aion2Flow.slnx -c Release --max-parallel-test-modules 1
dotnet publish src/Aion2Flow/Aion2Flow.csproj -c Release
```

The default publish output is:

```text
src/Aion2Flow/bin/Release/net10.0-windows/win-x64/publish/
```

## Current Limitations

- Playback and encounter history are available only for encounters captured during the current session, or imported
  from an export.
- If the overlay starts after the game, it may miss initial data and temporarily be unable to show some names, icons,
  boss HP values, or scene names. Return to character selection and re-enter the game, or teleport once, to refresh that
  data.
- A game update can change combat data and temporarily affect statistics. Install the latest release after major client
  updates.
- The rotation explorer is a first version: Cleric skills only, against a training dummy, with example stats until you
  enter yours; it doesn't count MP, other players' buffs and debuffs can't be placed yet, and there's no undo.

This project is not affiliated with, endorsed by, or sponsored by NCSOFT or any AION 2 publisher.

## Thanks

Aion2Flow by cloris-chan is the foundation of this overlay. If you'd like to support its author, see the
[Aion2Flow page](https://github.com/cloris-chan/Aion2Flow).

WinDivert by Basil captures the game traffic; see [third-party notices](./THIRD-PARTY-NOTICES.md).

The pictures of the game's maps in the frame **World bosses**, their teleport points and the places and respawn times of
Verteron's bosses come from [questlog.gg](https://questlog.gg/aion-2).
