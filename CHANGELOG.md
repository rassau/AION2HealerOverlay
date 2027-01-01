# Aion2Heal – patch notes

Changes in this healer version of Aion2Flow, newest first. The build number is in brackets; build N is released as
version 1.0.N. From build 75 on, each version starts with a short summary (**In short**), then every change in detail
(**In detail**); the builds before have the details only.
New meter columns start switched off: turn them on under **Settings → DPS meter → Main window metrics**.

## 1 Jan 2027 · build 168

### In short

- **Settings → General** has a new setting, **Add server postfixes**. Turned on, it shows the server of players who aren't on yours behind their name, such as Name[SIE]. Each frame that shows player names can go its own way.
- Fixed: a few players were shown with a wrong server, and when you compared stored runs a curve could have another player's colour.

### In detail

**Player names**
- With **Settings → General → Add server postfixes** on, everyone from another server than yours has their server's short name behind their own, such as Name[SIE]. Players of your own server keep the bare name. It's off at first. [168]
- The group frame, the fight graphs, the map, the PvP death recap, Players in sight, the MVP frame and the leader board each have a row of the same name in their tab (the leader board's is **Battle royale**), and it goes before the one in General: **As in General** (at first), **On** or **Off**. The DPS meter has its row under **Player names**; the details, the boss reviews and the playback go by it too. [168]
- The one in General takes the place of the option **Server name** in the DPS meter's **Player names**, which put the server behind the names of your own server's players too. If you had that on, the one in General is on. [168]
- The group frame and the playback's list of events can show the servers now as well; before, they couldn't. [168]
- While Players in sight shows the servers it's a little wider, so that the names keep their room: if yours stands at the right edge of the screen, move it to the left once. If a name is too long all the same, it's cut there and the server stays whole. [168]
- A few players were taken for players of another server, or of one that doesn't exist, and some of them were shown without their legion. They have the right server and legion now. In the player history, their runs and your notes from before this version stay under the wrong server, so they can be in it twice. [168]
- The playback's list of events now goes by **Name visibility**: with the names hidden it still showed them. [168]
- The fight graphs follow a change of the names' settings at once, also in a fight that's over. [168]

**Fight graphs**
- When you compare stored runs, every player's curve now has the colour the legend gives them: from the second comparison on it could have another player's. And two players no longer share a colour while another is free. [168]

## 1 Jan 2027 · build 167

### In short

- To change the overlay's **font** under **Settings → Visuals → Font**, type part of its name: a search lists the fonts that match, each shown in its own font. A row above it shows the font you use now.

### In detail

**Settings**
- **Settings → Visuals → Font** has a row with the **current font** and below it a search. Click into the search to see all fonts, or type a part of a name: "Luc" finds all Lucida fonts, "luc con" finds Lucida Console. Those whose name starts with what you type come first. [167]
- Each name in the list is shown in its own font. [167]
- A click on a font, or the arrow keys and Enter, changes the overlay at once. The list stays open so that you can try more than one; a click elsewhere or Esc closes it. [167]
- With a list open in the settings, the mouse wheel over it now scrolls that list. Before, it scrolled the page behind it. [167]

## 1 Jan 2027 · build 166

### In short

- You can now pick the overlay's **font** from those installed in Windows: **Settings → Visuals → Font**.
- The new slider **Font size** below it makes all texts smaller, down to half their size, and every frame shrinks with its text.

### In detail

**Settings**
- **Settings → Visuals** now starts with **Font**: pick one of the fonts installed in Windows, and every text in the overlay changes to it at once, also on the maps and in the graphs. **Segoe UI** is the overlay's own font, the one it had before. [166]
- The frames are made for Segoe UI. A wider font, such as Verdana, is drawn a little smaller, so that it fits. [166]
- Fonts without letters and digits, such as Wingdings, aren't in the list. A font you install while the overlay runs is in it after the overlay's next start. [166]
- **Font size** goes from 50 to 100 %, and 100 % is the size all texts had before. With a smaller one a frame's rows, columns and the pictures in them shrink too, so each frame takes only the room its texts still need. Maps, graphs, the buttons in the title lines and the skill monitor's icons keep their size. [166]
- The meter gets lower with a smaller font size, but never narrower than its row of buttons. Features you switch off take their button away. [166]
- Each frame's own **Scale** and the meter's **UI scale** are separate from it and stay as you set them. If you dragged the meter or the group frame's HP bars to a size of your own, that size goes with the font size and is back as it was at 100 %. [166]

## 1 Jan 2027 · build 165

### In short

- The **Leader board** now also shows each player's level.
- In the battle royale **Players in sight** shows behind each name how many players they've killed.

### In detail

**Leader board**
- A new column has each player's level in the match, which the game sends with every kill message. If someone in sight has gained a level since then, or you have, the board shows the new one. The board is a little wider now: if yours stands at the right edge of the screen, move it to the left once. [165]

**Players in sight**
- In the Abyss Outland the number of players someone has killed in the match stands behind their name, the same number as on the leader board. Without a kill nothing stands there. [165]
- A click on the new column head "Kills" sorts by it, the most first; a second click turns the order round. The order is for the battle royale alone: elsewhere, and after a restart of the overlay, the list goes by the column you had picked before. [165]

## 31 Dec 2026 · build 164

### In short

- **World bosses** now also shows in which direction a boss is from its teleport point, such as 250 m NE, so you know which way to fly after the teleport.

### In detail

**World bosses**
- In the brackets after a teleport point is how far the boss is from it in a straight line on the map, and now also in which of 16 directions: "Teleport: 8. Neglected Crematorium (250 m NE)" means 250 m to the north-east. North is up on the game's map and minimap. You see it below the frame's map, in the hover texts of its dots and in those of the bosses in **Settings → World bosses**. [164]
- Both are measured from the teleport point's place on the game's map. The game sets you down up to about 30 m beside it, so for a boss close by the direction can be one step off, such as N instead of NNE. [164]

## 31 Dec 2026 · build 163

### In short

- In the **group frame**, a debuff the overlay doesn't know yet turns the violet frame on too, until a heal has shown whether it can be removed.
- **Workflows** have two new conditions: **you enter the battle royale map** and **you leave the battle royale map**.
- In the battle royale **Players in sight** shows each player's gear points in brackets behind their level, such as 12 (18), and their six gear slots in the colour of the piece in each, so you spot a yellow weapon at once.
- The **map** shows the level and the gear points there too, at the players' icons, if **Ranks on player icons** is on.

### In detail

**Group frame**
- A debuff on which the overlay hasn't seen a heal yet turns the violet frame on, no matter how long it lasts. The first heal that shows it decides: if a healer's skill removes the debuff, it can be removed. If it's still there after Absolution, or after a Radiant Recovery or Recuperation that removed none, it can't, and it no longer turns the frame on. [163]
- With **All fights**, a heal after a meter reset also decides the debuffs from before it. [163]

**Players in sight**
- In the Abyss Outland the gear points stand in brackets behind the level: 12 (18). A green piece counts 2, a blue one 3 and a yellow one 4, so 24 at most. [163]
- The gear column there shows the six slots as small pictures: weapon, guard, helm, breastplate, greaves and boots. Each has the colour of the piece in it, and an empty slot is faint. Hover over them to read what's in each slot, or click the column's head to sort by the gear points. [163]
- The game sends what someone wears as they come into sight and every change while they're in sight, so the slots are up to date for as long as you see that player. [163]

**Map**
- With **Ranks on player icons** on, the icons in the Abyss Outland have the level and the gear points, such as 12 (18), instead of the Abyss rank. The higher level is drawn over the lower one. [163]

**Workflows**
- Two new conditions for the Abyss Outland: **you enter the battle royale map** goes off as you arrive in its waiting room, **you leave the battle royale map** once you're back on another map. [163]
- The battle royale map stays a PvP area as well. If you also have workflows for PvP areas, theirs come first and those for the battle royale map last, so that their scene stays. [163]
- If you went there from the Abyss, **you enter a PvP area** goes off again once you're back, after **you leave the battle royale map**, so that the Abyss gets its own scene again. [163]
- An older version of the overlay doesn't know the two new conditions: with such a workflow saved, it would start with every setting at its default and save over yours. [163]

## 31 Dec 2026 · build 162

### In short

- The frame **World bosses** always shows the next three bosses of your home map, numbered 1 to 3, in its lines and on its map. The ones you ticked are gold, the others white.
- In the **group frame** the violet frame now marks someone with a debuff that a heal can remove. The lasting debuffs a dungeon puts on everyone at the start no longer turn it on once the overlay knows them.
- The overlay learns by itself which debuffs those are, from what Radiant Recovery, Absolution and the healers' other skills do. You can turn the learning off in **Settings → General**.

### In detail

**World bosses**
- The next three bosses to come on your side's home map are in the frame all the time, ticked or not, with their number in front, in the order they come. A boss whose time shows a dash doesn't count: away from that map, those that come back within 3 hours soon drop out, as the game only tells their times there. [162]
- On the frame's map each of the three has a ring, and its number stands before the time left: "1. 6m". Below the map are the teleport points nearest to the three, with the same numbers. [162]
- Gold is now a boss you ticked, no matter with which tick, and white one you didn't, in the lines and on the map. A boss that's up is green on the map, ticked or not. [162]
- As before, only the bosses ticked under **Notify** give notice and play a sound. [162]
- **Show the next 3 bosses** in **Settings → World bosses** is on at first. With it off, the frame and the map go by your ticks only, as before. [162]

**Group frame**
- The violet frame marks a member with a debuff that a heal can remove. Until now every debuff turned it on, the lasting ones a dungeon puts on everyone at the start too, so in some dungeons everyone was violet all the time. The debuff icons still show every debuff. [162]
- The game doesn't say which debuffs can be removed, but it does say which skill has just removed one. The overlay learns from that: a debuff that a healer's skill removed can be removed. One that's still there after Absolution, or after a Radiant Recovery or Recuperation that removed none, can't. [162]
- Radiant Recovery and Recuperation only remove one or two stacks. So when one of them did remove something, the overlay concludes nothing about what's left. The same goes for Absolution below level 10. [162]
- It starts with over 300 debuffs it knows from recorded fights. [162]
- New switch **Learn which debuffs can be removed**, in **Settings → General** and in the group frame's tab, on at first. With it off, the overlay no longer watches what the healers' skills remove, which spares it a little work, and goes by what it has learned so far. [162]

## 31 Dec 2026 · build 161

### In short

- The frame **World bosses** has a map now that opens and closes with the game's own map: the bosses of Altgard or Verteron, the next one to come marked with a ring, and below it the teleport point nearest to that boss.
- A second reminder shortly before a boss comes, with its own time and sound: 1 minute before and the clean sonar at first.

### In detail

**World bosses**
- Below its lines the frame now has a map of your side's home map, Altgard or Verteron, with its 24 bosses. The next one to come is in gold with a ring, the others you ticked are white with the time left, green while they're up, and the ones you didn't tick are faint. Since build 162 these colours, and what's said below of the next boss, only hold with **Show the next 3 bosses** off. [161]
- The map opens with the game's own map window and closes about a second after it. The overlay goes by what the game sends for that window, not by the key: an "m" typed in the chat doesn't open it, and it works with another key for the map too. In the city the game sends nothing for its map, so there it stays closed. Older recordings suggest that it works on Verteron too, but nobody has tried it there yet. [161]
- Below the map are the next boss's name and the teleport point nearest to it, with the number it has in the game and how far the boss is from it: "Teleport: 9. Marsh Outpost (120 m)". Four bosses are on islands without a teleport point; for them it's 880 m or more. [161]
- The next one is the first to come of the bosses you ticked, no matter with which tick; if none is ticked, of all 24. [161]
- While the overlay has focus the map shows too, so you can place the frame. Hover over a dot for the boss's name, its time and its teleport point. The list in **Settings → World bosses** has the teleport point in each boss's hover text too. [161]
- There's no map until the game has told the overlay the times of your home map, so go there once. [161]
- **Map** in **Settings → World bosses** shows it with the game's map (at first), always or never, and **Map size** sets how long its sides are: 200 to 800 px, 320 at first. Both are in the Visuals tab too. [161]
- New: the **Second reminder**. Shortly before a boss ticked under **Notify** comes, a second sound plays. It has its own time (1 to 60 minutes, 1 at first), its own sound (the clean sonar at first) and its own volume. It's on at first. [161]

## 30 Dec 2026 · build 160

### In short

- New frame **Battle royale** for the Abyss Outland: how many players are left, when each level opens, when the poison comes and how much HP it takes from you. The two crossed swords in the meter's title bar turn it on.
- New frame **Leader board** for the Abyss Outland: who has killed how many, with their class, and whether they're still in the match. The crown turns it on.
- **Players in sight** works in the Abyss Outland now: the distances show, and you see each player's level and how good their gear is.
- The frame **World bosses** is only as wide as its text now, and you can drag its bottom right corner to size it.

### In detail

**Battle royale**
- The two crossed swords in the meter's title bar turn the new frame **Battle royale** on. It's off at first. In the Abyss Outland it comes up by itself, already in the waiting room, with the time until the match begins. The mouse goes through it while the game has focus. [160]
- It shows which of the 6 phases is on, how many players are left, and what comes next on each of the three levels, with the time until then: the level opens, its poison begins, the poison gets stronger. It also counts down to the elite monsters. [160]
- The level you're on is highlighted. From half a minute before the poison comes to your level the frame is gold and counts down at the top; in the poison it's red and shows the HP you lose each second. The highlight and the gold need your own position, as the map does; without it only that level's line turns gold. [160]
- At the bottom are your level and your gear's points. Once you're out it's your place. [160]
- The times come from seven recorded matches, two of them to the end, which all kept to the same timetable, counted from the start of the match: the lower level opens after 0:20 and has poison from 6:20 on, the middle level opens after 5:20 and has poison from 9:50 on, the upper level opens after 9:20. The elite monsters come after 3:20. A level's poison gets stronger 30 and 60 seconds after it began. That the upper level's poison begins after 10:50 is worked out from the game's warnings; no recording shows it yet. [160]

**Leader board**
- The crown in the meter's title bar turns the new frame **Leader board** on. It's off at first. It lists everyone who has killed someone in this match, the most kills first, with their class icon. Whoever is out is dimmed and has a gravestone, and your own line is highlighted. [160]
- It shows 10 players at first, 1 to 30 as you set in **Settings → Battle royale**. If you've killed someone and aren't among them, you're listed below them. [160]
- It counts the kills the game announces in its top right corner. If you start the overlay in the middle of a match, the kills before that are missing. [160]

**Players in sight**
- In the Abyss Outland the frame now shows the players' distances and direction arrows as it does everywhere else. Before, the overlay didn't know this map and didn't recognise your own character there. [160]
- Everyone in the Abyss Outland counts as an enemy, players of your own side too. [160]
- There the columns for rank and combat power show the player's level in the match and their gear. The sound for enemies of high rank stays quiet there. [160]

**World bosses**
- The frame is as wide as its text needs, no wider, and its bottom right corner sizes it, as with the other frames. [160]
- The Dimensional Invasion no longer has a time before it opens: it comes in about every second hour, and nothing the game sends tells in which. Its notice still comes as it opens. [160]
- The **Abyss Outland** is in the list too, with a time and a notice ahead like the bosses. It opens every half hour from 11:10 to 13:40 and from 20:10 to 23:40 server time. [160]

**Workflows**
- The Abyss Outland counts as a PvP area: **you enter a PvP area** goes off as you arrive in its waiting room, **you leave a PvP area** once you're back on another map, and **Not in PvP areas** covers it. [160]
- The overlay now knows more of the game's maps: further Abyss Corridors, where **you enter a dungeon** goes off too, and two new games of the Shugo Festival. Until now it didn't notice that you had arrived there, and everything went on as on the map before. [160]

**Meter**
- For the two new buttons the meter is another 44 px wider at 100 % UI scale wherever its title bar sets the width. A meter whose columns make it wider keeps its width. [160]

## 30 Dec 2026 · build 159

### In short

- New frame **World bosses**: when the world bosses of your home map and the Abyss come, and how long until then. It's off at first: the alarm clock in the meter's title bar turns it on.
- Tick **Notify** for a boss, and a few minutes before it comes the frame shows it, with a sound. Tick **Always**, and it's in the frame all the time.
- **Settings → World bosses** lists every boss with its spawn time and the time left.
- The same list has the Shugo Festival (at every full hour) and the Dimensional Invasion (at half past, but not in every hour). As soon as an invasion opens, its notice tells you which one it is.

### In detail

**World bosses**
- The alarm clock in the meter's title bar turns the new frame **World bosses** on. It's off at first. While the game has focus, nothing of it shows until a boss is in it, and the mouse goes through it. [159]
- **Settings → World bosses** lists the 24 bosses of your side's home map (Altgard for Asmodians, Verteron for Elyos; both are listed until you've been on yours) and those of the lower and the Middle Abyss, each with its spawn time by your PC's clock and the time left until then. Hover a boss to see how long it takes to come back after it's killed. [159]
- Each boss has two ticks, none set at first. **Notify**: a few minutes before the boss comes it shows in the frame in gold, with a sound; once it's up it's green, until it's killed, or for a few minutes if you aren't on its map. **Always**: the boss is in the frame all the time, with its spawn time and the time left. [159]
- How many minutes ahead the notice comes is up to you: 1 to 60, 5 at first. So is its sound: one of the other alerts' sounds or one of your own, with its own volume and **Play sound** to try it, or none. [159]
- The times come from the game itself, to the second; the overlay asks no website. The game tells them only while you're on the bosses' map, so go there once; the map window needn't be open. The overlay keeps them when you leave, and for its next start. [159]
- Once a boss has come without you there, the game hasn't told its next time. For bosses that take 6 hours or longer the overlay then works it out, for those with 4 hours about 12 hours ahead, and marks it ≈: they're killed soon after they come, so it's usually right to a few minutes. The others show a dash until you're on their map again. [159]
- After the weekly maintenance all bosses of your home map are up, and their times start anew: they show a dash until you're there again. [159]
- The Abyss's bosses come at fixed times that go by the artifact siege. The overlay knows them once you've opened the Abyss's entry window. [159]
- Two hourly events stand at the end of the list, with the same two ticks. The **Shugo Festival** opens at every full hour, all its games at once. The **Dimensional Invasion** opens at half past, but not in every hour, and the game only tells at that moment whether one opens and which: Beritra Air Raid, Accursed Sword or Incursion of the Spirits. So its notice comes as it opens, not before. [159]
- Both are open to join for 3 minutes. As long as they are, they're in green, with the time you still have. [159]
- For the new button the meter is another 22 px wider at 100 % UI scale wherever its title bar sets the width. A meter whose columns make it wider keeps its width. [159]

## 29 Dec 2026 · build 158

### In short

- The **boss review** now shows each player's DPS, DPS alive and time alive too.
- **Switch sides** turns the review's table: the players down the side and the attacks across the top, or the other way round.
- You choose how the review's cells are coloured: by deaths or by damage, with each player's highest value in red or as a colour map from green over yellow to red.

### In detail

**Boss review**
- The first rows are each player's **DPS**, **DPS alive** and **Time alive** (in seconds and percent), the same numbers as in the meter. In the review of all pulls they go over all the pulls the player was in. [158]
- The new button **Switch sides** at the top turns the table: the players down the side and the attacks across the top, and back. [158]
- The list beside it sets the colours. **Max per player**, chosen at first: the redder, the closer to that player's highest value. The three colour maps go from green, the lowest number, over yellow to red, the highest: **Colour map per player** and **Colour map per attack** have a scale for each player or each attack, **Colour map over players and attacks** has one for the whole table. Empty cells have no colour. [158]
- **By deaths** and **By damage** set what the colours go by: how often the attack killed the player, or how much damage they took from it. At first it's the deaths, so nothing is red in a pull nobody died in. [158]
- The next review opens the way you set the last one, also after a restart. [158]
- If the table is wider than the screen, scroll it sideways: the names on the left stay in place. [158]

**Tabs**
- Clicking the tab that's open no longer takes its highlight away: in the settings, a player's details, the fight graphs, the player history and the digital twin library. [158]

## 29 Dec 2026 · build 157

### In short

- New **boss review**: right-click a boss fight's title bar in the DPS meter to see how much damage each player took from which attack, and which attacks killed them. For one pull, or for all pulls of that boss in the run.
- Nearly all the attacks you have to react to are named the same way now: first the attack, then, after a colon, what to do about it, such as "Stomp: jump twice".
- New setting **Show only what to do**: the frame **Next mechanic** then shows just "jump twice".
- The bosses' plain swings have names too now, so you can tell them apart in the list of their attacks.

### In detail

**Boss review**
- A right-click on a boss fight's title bar, of the fight going on or of an earlier one in the list, live or in a history entry, offers **Review this pull** and **Review all pulls**. The review opens in a frame of its own beside the meter. That of a fight still going keeps updating. [157]
- It's a table with the attacks of the boss and his adds down the side and the players across the top. Each cell has the damage the player took from the attack and, in brackets, how often it killed them. The sums are in the first column and, since build 158, in the row **All attacks**. [157]
- What killed most often is at the top, then what did the most damage. Your group's columns come first, then everyone else's, whoever died most on the left of each. **Statistics scope** decides whose columns you see, as in the meter. [157]
- The attacks have the names from **Settings → Next mechanic → The bosses' attacks**, your own included. One without a name goes by its number. Hover a cell for the full damage, the number of hits and the hardest one. [157]
- **Review all pulls** adds up all of the boss's pulls in this run of the dungeon, those in other history entries too, for example after you reset the meter. [157]
- The game no longer tells what killed a player, so the overlay goes by the last hit before the death, the hardest if several landed at once. About one death in 20 has no such hit, for example after a fall. Those are in the row **No hit seen**. [157]

**Next mechanic**
- An attack's name follows one rule, in all four languages: the attack in front, what to do about it after a colon, such as "Belly laser: get close behind him". That's so for 405 of the 407 attacks ticked at first. The other two have no colon, because nobody knows an answer to them. [157]
- What to do was checked once more against the recorded fights, the shapes of the attacks in the game's data and public guides, and some of it changed. It's still our reading, so one may be wrong. [157]
- New setting **Show only what to do** in **Settings → Next mechanic**, off at first. With it on, the frame shows only what comes after the colon, both for what the boss is casting and for what comes next. A name without a colon is shown in full, and so is what landed last. It goes for names of your own too, if you write them the same way. The list in the settings always has the whole names. [157]
- Of the 69 attacks that had only a number in the list, 66 have a name now, mostly the bosses' plain swings, such as Eternal Ludra's "Cleave on the tank". Their number still stands beside it. They aren't ticked at first and stand at the end of their boss's list. [157]
- The frame leaves out what else may come if that reads the same as the first row, such as "step aside" twice. [157]
- Names and ticks of your own stay as they are. [157]

## 28 Dec 2026 · build 156

### In short

- **Settings → Next mechanic** now lists the bosses' attacks: tick which ones the frame shows and counts down to, and give any of them a name of your own.
- The list goes by kind of dungeon (Expedition, Transcendence, Sanctuary), then by dungeon, with the bosses in the order they're killed in.
- An attack without a name shows its number, such as "Attack 1606140", so you can tell such attacks apart.
- **Export** and **Import** pass your names and ticks on to others.

### In detail

**Next mechanic**
- New list **The bosses' attacks** in **Settings → Next mechanic**, below the frame's other settings. A tick says whether the frame shows an attack; it leaves out the others in every row, also when it tells what comes next. At first the attacks you have to react to are ticked and the plain swings aren't; tick those too if you want them. **Select all**, **Clear all** and **Default** do it for a whole boss. [156]
- It has 50 bosses at first, by kind of dungeon, dungeon and kill order. The normal and the hard version of a boss are one entry. Bosses outside those dungeons, such as the field bosses, stand under **Other places**. [156]
- An attack without a name goes by its number, in the frame and in the list, instead of just "Attack". The list shows the number of every attack. It's the same in every run, for everyone, until a game update changes it. [156]
- The pencil next to an attack renames it: Enter or a click elsewhere keeps the new name, Esc cancels. Left empty, the attack gets its original name back; hovering it shows that name. [156]
- **Export** saves your names and ticks to a file you can pass on, for every boss you changed something for. **Import…** reads such a file from someone else and asks whether you want only the names or the ticks too. What the file has replaces yours, the rest stays as you have it. **Undo**, right after the import, takes all of it back. [156]
- A boss or an attack the overlay doesn't know yet joins the list once you see it in a fight with the frame on, and stays there. [156]
- A few attacks belong to more than one boss: their tick and their name count for all of these bosses. Hovering such an attack tells which ones. [156]
- What comes next is told more carefully: only what comes within a minute, and in white only if the recorded fights agree on the time as well as on the attack. [156]

## 28 Dec 2026 · build 155

### In short

- The frame **Next mechanic** can leave out what comes next. It then tells only what's certain: what the boss is casting and what landed last.

### In detail

**Next mechanic**
- New setting **Show what comes next** in **Settings → Next mechanic**, on at first. With it off, the frame tells only what the boss is casting, with the time until it lands, and what landed last, with the damage its hits did to you. The second row then tells only what else is still on its way, such as a bomb you carry. While nothing is, the first row has just a dash; before the boss's first mechanic of a fight the frame doesn't come up yet. [155]
- Switching it counts at once, also in the middle of a fight. The overlay follows the fights with it off too, so what comes next is there again as soon as you turn it back on. [155]

## 28 Dec 2026 · build 154

### In short

- New frame **Next mechanic**: in a boss fight it tells what the boss is casting and when it lands, what comes next, and what landed last and how much damage it did to you.
- The game calls most of its bosses' attacks just "Attack", so the overlay brings more than 400 names of its own, most of them with what to do, such as "Stomp: jump twice". Eternal Ludra's mechanics are in, on normal and on hard.
- It's off at first: a new button in the meter's title bar turns it on.

### In detail

**Next mechanic**
- While the boss casts something you have to react to, the first row tells in gold what it is, with the time until it lands and a bar that runs out. The game announces each cast as it begins, so there's no guessing there; only how long an attack takes to land after its cast, such as a bomb you carry, comes from the recorded fights. [154]
- Between his casts the first row tells what comes next and when. The game doesn't announce that, but most bosses go by a script, so the overlay works it out from 375 recorded fights with 49 bosses. In white it was right more than 9 times in 10 when we tried it on those fights; dimmed and with a question mark it's only a guess, and the row below tells what else it may be. [154]
- The second row tells what lands after that, and the third what landed last, with the damage its hits did to you in red (damage over time isn't counted). Plain swings at the tank are left out; since build 156 you can tick them in the settings. [154]
- Where the game has a telling name for an attack, the frame mostly uses it, often with what to do added. The others are ours, in all four languages, and since build 157 nearly all of those ticked at first tell what to do after a colon. They're our reading of the recorded fights and of public guides, so one may be wrong. Where nobody knew more, our name just describes the attack's shape. [154]
- At Ludra's Trial it counts down to every circle on you and to the deadly hit. [154]
- For a boss the overlay has no recorded fight of, it tells at first only what he's casting, mostly just as "Attack" (since build 156 with its number), as the game has no other name for it. From your second pull on it tells what comes next too, at first only as a guess and as far as you got before, until you close the overlay. [154]
- It goes by any boss within sight that's being fought, also one only others are fighting; of several at once by the one whose attack lands first. [154]
- It's off at first. Its button (a numbered list) sits in the meter's title bar right after Ludra's Trial's; a click turns the frame on or off, and it's gold while the frame is on. It stays as you left it, also after a restart. [154]
- Between the fights nothing of it shows while the game has focus. While the overlay has focus it shows an empty body, so you can drag it to where you want it. Folded with its eye or by **Minimize all frames**, it stays hidden during a fight too. [154]
- The new tab **Settings → Next mechanic**, which the frame's gear opens, has its **Scale** and **Opacity**; both are under **Visuals** too. Like the other features it can be disabled at the top of its tab; its button leaves the meter's title bar then. [154]
- The mouse always goes through it to the game while the game has focus, so it has no hand. Scenes and workflows leave it as it is, so none of them turns it off as you enter a raid. [154]
- For the new button the meter is another 22 px wider at 100 % UI scale wherever its title bar sets the width. A meter whose columns make it wider keeps its width. [154]

## 28 Dec 2026 · build 153

### In short

- New frame for Ludra's Trial: it comes up by itself and shows the 36 squares large, with the one safe square in green, where you stand and a line from you to it.
- The safe square fills in once it really protects you: only after one of the trial's waves has hit it with someone standing on it.
- It's off at first: a new button in the meter's title bar turns it on. Put it anywhere and size it by its corner or with a slider in the settings.

### In detail

**Ludra's Trial**
- When Eternal Ludra casts Ludra's Trial and the floor splits into 36 squares, a frame of its own comes up by itself and goes again when the squares do; the game keeps the focus. It shows the floor from above, north up like the game's minimap: the one safe square in green, you as a white dot, and a green line from you to the middle of the safe square, unless you already stand on it. [153]
- The safe square is filled in with solid green while it protects you. It only does that once one of the trial's waves, about 4, 8, 11 and 15 seconds after the squares appear, has hit it with someone standing on it. [153]
- It's off at first. Its button (a square cut into nine) sits in the meter's title bar right after the centre line's; a click turns the frame on or off, and it's gold while the frame is on. It stays as you left it, also after a restart. [153]
- Between the trials nothing of it shows while the game has focus. While the overlay has focus it shows an empty floor: drag it to where you want it, and drag the grip in its bottom right corner to size it. Its place and its size are kept. [153]
- The new tab **Settings → Ludra's Trial**, which the frame's gear opens, has a **Size** slider for how wide and tall the floor is, from 100 to 1000 px (300 at first), and one for its **Opacity**; both are under **Visuals** too. Like the other features it can be disabled at the top of its tab; its button leaves the meter's title bar then. [153]
- The mouse always goes through it to the game while the game has focus, so it never takes a click from you in the fight. That's why it has no hand. [153]
- Folded with its eye or by **Minimize all frames**, it still comes up during a trial and folds again afterwards. Scenes and workflows leave it as it is, so none of them turns it off as you enter the raid. [153]
- The game tells the overlay where you are only now and then. Dot and line are faded while your last known place is more than 2 seconds old, and they're left out once it's more than 10 seconds old. The squares and the safe one show all the same. [153]
- During the trial the overlay now knows your place more often: each wave tells it, and so does the square you stand on once a wave has hit it. The map frame, which still marks the safe square as before (**Settings → Map → Ludra's safe square**), goes by that too. The new frame works without the map. [153]
- For the new button the meter is 22 px wider at 100 % UI scale wherever its title bar sets the width. A meter whose columns make it wider keeps its width. [153]

## 25 Dec 2026 · build 152

### In short

- The boss's HP bar also shows when the boss will die at the pace so far, such as "Dies in 1m 30s".

### In detail

**DPS meter**
- The boss's HP bar tells how long the boss has left to live if his HP keeps going down as fast as it has since the pull, in green: "Dies in 45s", or "Dies in 1m 30s" from a minute on. It shows from 10 seconds into the fight on and is worked out anew every second; early in a fight it's a rough guess. [152]
- It shows while your damage is enough to kill him before his timer runs out. When it isn't, the bar tells instead how long he'll be enraged, such as "Enrage 24s". A boss with no timer, neither the game's nor your **Boss time limit**, always shows how long he has left. [152]
- Where the game gives the boss no timer and others had already hurt him before your fight with him began, the time and the pace line go by the HP he had then. [152]
- The setting **Pace line** under **Settings → DPS meter** shows or hides it together with the line. [152]

## 25 Dec 2026 · build 151

### In short

- A boss's HP bar has a pace line now: while his HP is left of it, your group's damage is enough to kill him before he enrages.
- When you're too slow, the bar tells how long the boss will be enraged.

### In detail

**DPS meter**
- New **pace line**: an upright light blue line on the boss's HP bar that moves from full HP to none while the boss's timer runs. It stands where his HP would be right now if the damage on him went in evenly and killed him exactly when the timer runs out. HP left of the line: you're on pace. Right of it: you're too slow. [151]
- When you're too slow, the bar also tells how long the boss will be enraged if you keep up the pace you've had so far, such as "Enrage 24s". It shows from 10 seconds into the fight on and is worked out anew every second. Once the timer has run out, the line is gone and the time stays: it's the whole time from the enrage to the kill. [151]
- The timer is the one the game gives the boss, such as 4 minutes for Vakron, 5 for Atiel or 10 for Eternal Ludra. A boss without one goes by your **Boss time limit** (Settings → General), counted from the first hit; while that's off, he has no line. [151]
- The DPS check of a boss fight, which you turn on with the Boss time limit, goes by the game's timer too where the boss has one. [151]
- New setting **Pace line** under **Settings → DPS meter**, right below **Target status bar**: shows or hides the line and the time; shown at first. [151]
- Only the fight going on has the line; history entries and training dummies don't. [151]

## 25 Dec 2026 · build 150

### In short

- A boss who goes after someone running past him is no longer counted as pulled: his fight starts, with the right time and DPS, when your group hits him.

### In detail

**Boss fights**
- When someone runs past a boss, such as a mate running ahead while the rest of you fight the first one, the boss goes after them for a few seconds, casts at them and walks back. His fight used to start right there and ran on until he died: Manager Nasium in Dying Dramata's Nest showed 364 seconds instead of 157, with less than half the real DPS. His fight now starts when your group hits him, or with his own casts right before that. [150]
- A boss fight is only listed once someone has hit the boss. A boss who only went after a runner, or who cast at you once after a wipe, no longer shows as a fight without any damage. [150]
- That also corrects what goes by the boss fights: the time and DPS in the bottom bar, the workflows that react to the start or end of a boss fight, the boss participation for the loot, and the count of bosses in the player history. [150]
- Hits that still land right after a wipe, such as a ground effect ticking on or a summon's last blow, no longer start a try of their own, so the wait until your next try doesn't count into it either. [150]
- Fights already saved in your history keep the time they were saved with. [150]

## 23 Dec 2026 · build 149

### In short

- When Eternal Ludra casts Ludra's Trial and the floor splits into 36 squares, the map frame shows the one safe square in green, with an arrow to it.

### In detail

**Map**
- Eternal Ludra casts Ludra's Trial at about 50% and again at about 24% of his HP: the floor splits into 36 squares, and 19 seconds later a hit kills everyone who isn't standing on the one safe square, which is at a random place each time. The map frame shows that square from the moment the squares appear: in green, in its true size and place, with an arrow from you to it unless it's right beside you. [149]
- The other 35 squares show as thin outlines, so you can count from the edge which one it is. All of them are drawn over the players' icons, which would hide the floor once your force stands on it; they disappear when the squares in the game do. [149]
- New setting **Ludra's safe square** under **Settings → Map**, right after **Hidden Cubes**: shows or hides the squares; shown at first. [149]
- As with everything on the map, the squares need your own position: they're faded while it's more than 2 seconds old and gone once it's more than 10. [149]
- All this was read from raids before Season 2. If the game has changed the squares since, the map doesn't show them. [149]

## 23 Dec 2026 · build 148

### In short

- The hover texts that tell what a skill does are up to date with Season 2 for every class: new numbers, effects and specializations.
- The Brawler's skills have hover texts now too.
- Where the game's update of 23 Dec changed a skill once more, its hover text says so.

### In detail

**Skills**
- The hover texts of the class skills and their specializations are those of Season 2, checked against the official patch notes of 16 Dec; they were from early November. Light of Protection, for one, gives 5.5–17.5% PvE Damage Boost and Tolerance, no longer 10.5–22.5%. They show wherever hovering a skill or a buff tells what it does: in the group frame, the DPS meter's rows of your own skills, a fight's details, the Digital twin library, the skill monitor's settings, the PvP death recap and the Rotation explorer. [148]
- The Brawler's 35 skills have hover texts for the first time, the active skills and stigmas with their specializations. A Brawler's details now also list the specializations seen in the fight, on the **Digital twin** tab, as for the other classes. [148]
- Skills that the game's update of 23 Dec changed once more have that in their text too. Where the update only names a percentage, it's a last line, such as "Update of 23 Dec: +50% PvE damage, not yet in the numbers above" for Noble Aura. [148]
- Changes to PvP alone aren't in the texts, such as the update's general cut of PvP damage by about 50%. [148]
- There's one text for each skill, so fights from before Season 2 show the new ones too. [148]
- The ranges of Survival Stance, Corrode and Empyrean Lord's Grace no longer have a stray comma, as in "by 20,–800". [148]

**Rotation explorer**
- Its hover texts are the new ones as well, but it still calculates with the skills as they were before Season 2, numbers and specializations alike. [148]

## 23 Dec 2026 · build 147

### In short

- The Chanter's **Tempest's Call**, which took Sprint Mantra's place in Season 2, has its own name, picture and hover text.
- Skills that showed as a bare number since Season 2 now show under their skill's name and picture.
- The skill monitor no longer loses a buff on you when it's cast again.

### In detail

**Skills**
- **Tempest's Call** (German Sturmzauber, Korean 폭풍의 주문) is the Chanter's stigma that took Sprint Mantra's place in Season 2. Wherever the overlay shows skills it has its name, its picture and its own hover text with its specializations. The text leaves out the lower Heal Boost, which the game's update of 23 Dec removed. [147]
- The game gave it Sprint Mantra's numbers, so your fights from before Season 2 show the new name too. [147]
- A hit, heal or buff of a class skill that the game sends under a number the overlay's skill data doesn't have yet counts as that skill: in its row, with its name and picture, instead of a row with a bare number. Hits of Upward Strike and Burst Arrow came like that, and buffs of Benevolence, Radiant Benediction and a few other skills. The totals stay the same; older fights show it too. [147]

**Skill monitor**
- A buff on you stays in the monitor when it's cast again while it's still on. Before, many left it with the second cast, as the game then sends them under a number the overlay's skill data doesn't have, and Light of Protection moved to the slot of Undefeated Mantra, the Chanter's skill with the same effect. [147]
- Buffs on you, debuffs on your target and cooldowns that come under such a new number show in their skill's slot, such as the buff of Radiant Benediction since Season 2. [147]

## 21 Dec 2026 · build 146

### In short

- A new button in the meter's title bar shows a thin vertical line through the middle of the game's screen; off at first.

### In detail

**Centre line**
- A thin gold vertical line from the top to the bottom of the screen, exactly through its middle, on top of the game. The mouse always goes through it, whatever the hand and the click settings, and it never takes the focus; it isn't in the taskbar or Alt+Tab. [146]
- It goes on the game's screen: placed as it shows and again each time the game comes to the front; while another program is in front it stays where it is. Shown from the meter while the overlay is in front, it starts on the meter's screen. [146]
- Its button (a vertical line between two arrows) sits in the meter's title bar right after the player recap's, gold while the line shows; a click shows or hides it. It has no settings tab and no feature switch, so the button is always there. The line is off at first and stays as you left it, also after a restart. [146]

## 21 Dec 2026 · build 145

### In short

- The bottom bar can now also show **Taken***, the damage you and your party took, next to your own **Taken**.
- Under **Bottom bar**, **UHS*** and **Rec.*** are the UHS and recovery time of you and your party, which the bar showed before too; the plain **UHS** and **Rec.** there are yours alone, like the bar's other values.

### In detail

**DPS meter**
- **Bottom bar** (Settings → DPS meter) has three more Show/Hide items, each right after its own: **Taken*** after **Taken**, **UHS*** after **UHS** and **Rec.*** after **Rec.**, with their hover texts; its row now counts 21. [145]
- **Taken***, **UHS*** and **Rec.*** are you and your party's added up (not your force's), whatever the Statistics scope, over what the bar counts: the boss fight you're in while it goes on (then its **Sum** row's values), else the table, or with **Dungeon overview** off the boss fight in its place. **Taken*** is the damage they took while their missing HP counted, which **Rec.*** divides **UHS*** by. [145]
- Each sits right after your own value in its column's place; **UHS*** and **Rec.*** look as the bar's UHS and recovery time did, **Taken*** like your **Taken**. [145]
- **UHS** and **Rec.** picked for the bar are now yours alone, as your row has them (– while you aren't in what the bar counts), like every other value there, coloured like the meter's UHS column. **Taken** stays yours. [145]
- Until you pick under **Bottom bar**, the bar shows **UHS*** and **Rec.*** while the UHS and Rec. columns show, as in 1.0.138. [145]
- The hover texts of **Bottom bar**, of the new values and of the **Sum** rows say so in all four languages. [145]

## 21 Dec 2026 · build 144

### In short

- Fighting a boss or a whole dungeon alone, or a training dummy, the meter now shows a row for each of your skills instead of the players, your skills ranked against each other by DPS.
- New setting **Solo content DPS meter** (Settings → DPS meter) picks their columns from the values your details show for each skill: DPS, Σ DMG, Σ Heal, Hit Count, Critical, Smite, Multi-Hit and Evade at first.
- **Always show Solo content DPS meter** shows your skills in every fight, also in a group. The bottom bar counts as before.

### In detail

**DPS meter**
- A table you fight alone shows a row for each of your skills in place of the players: the dungeon overview, the boss fight section and the list of boss fights, history entries too. So a dungeon you run alone and its boss fights, a boss you fight alone in the open world, and every training dummy pull of yours, also in a group. [144]
- A member of your party or force in a table always brings the players back, whatever the Statistics scope; another player only when the Statistics scope lists them (under All, the default, everyone) and they did damage in it (in a boss fight: on its boss). A player who only healed you or only took damage doesn't count, nor do NPC helpers and summons. A boss fight also shows the players while a member of your group is anywhere in its scene. [144]
- Live, a table turns to your skills only once it has run 3 seconds (a boss fight also once it's over), so a group's pull doesn't flash your skills before your mates' first hits; it turns back to the players at once. A training dummy pull turns at once. [144]
- Each row is one of your skills as your details count it, over the table's time; a boss fight's counts your damage on its boss only, as its rows do, so the skills' damage adds up to your row's. A skill that heals has its healing in the same row. [144]
- The rows go by DPS, the highest first (then by healing), each with a bar in your colour; **Visible rows** counts them as it counts players. The headings show the details' names with their hover texts. A click on a row opens your details for its table or boss fight. [144]
- **Solo content DPS meter** (Settings → DPS meter, right below **Boss fight list**) has a Show/Hide for each of its 30 columns, named as in the details: DPS, Σ DMG, HPS and Σ Heal as the meter's own, the damage values (Direct, Periodic DMG, Max, Min, Avg, Hit Count, Periodic Hits, Share, Stagger, as rates of the skill's hits Critical, Perfect, Smite, Multi-Hit, Front Attack, Back Attack, Weapon Parry, Perfect Weapon Parry, Shield Block, Perfect Shield Block, Endurance and Regeneration, as rates of its attacks Evade and Invincible) and the healing values (Direct Healing, HoT, Drain Heal); its row says how many show, 8 of 30 at first. The meter widens for them while a table shows skills. [144]
- **Always show Solo content DPS meter** (off at first) shows your skills in every table and boss fight at once, also in a group; one you take no part in shows none. The tour's example entry keeps its players. [144]
- The bottom bar, the details, the details frames, the MVP frame and the fight graphs count the players as before; a table showing skills leaves out its Sum rows. [144]
- The hover texts of the new settings and of the skill columns are in all four languages. [144]

## 21 Dec 2026 · build 143

### In short

- While you're in a boss fight, the meter's bottom bar shows that fight: its total DPS, UHS, recovery time, time and your own values. Outside boss fights it shows the dungeon overview's, as before.
- With **Dungeon overview** turned off, the bottom bar shows the boss fight shown in its place.

### In detail

**DPS meter**
- The bottom bar counts a boss fight you're in while it goes on (a training dummy pull too): the total DPS, the UHS and recovery time of you and your party, the time and your own values picked under **Bottom bar** are that fight's. Once it's over, and between pulls, they're the table's (the dungeon overview) again, as before. [143]
- A fight is yours once you or your party hit its boss and it lists you (it lists everyone who hit, healed or took damage while it went on), so a healer's fight is theirs while the party hits the boss, and another group's boss fight nearby doesn't take the bar, even while you fight or heal next to it. With two of yours going on at once, the one under the boss bar counts, else the newest. [143]
- With **Dungeon overview** off, the bar counts the boss fight shown in the table's place, whoever's (your values – while you aren't in it); before the map's first pull it counts nothing: 0 DPS, no UHS, no time, – for the recovery time and your values. [143]
- A history entry counts its table, also one saved mid-pull, or with **Dungeon overview** off its boss fight in the table's place. With **Boss battles only** nothing changes: the table is the boss fight there. [143]
- The hover texts of the bar's time, DPS, UHS and recovery time, of **Bottom bar** and of **Dungeon overview** say so in all four languages. [143]

## 21 Dec 2026 · build 142

### In short

- New setting **Bottom bar** (Settings → DPS meter): pick which of your own values the meter's bottom bar shows, any of the meter's columns, in the same order as the columns.
- The meter grows wider when the bottom bar needs the room.

### In detail

**DPS meter**
- **Bottom bar**, right below **Meter records**, has a Show/Hide for each of the meter's 18 columns, named by their headings; its row says how many the bar shows. The bar shows them left of the total DPS in the order of the meter's columns, so dragging a heading moves them there too. [142]
- Each value is yours as your row in the table has it, formatted and coloured like the column; – while you aren't in the table. Hovering over one shows the column's hover text as yours. The boss share shows while a boss bar is up, as its column. [142]
- Until you pick under **Bottom bar**, the bar shows the UHS and recovery time of you and your party while their columns show, as before; with both columns on, they now come in the table's order (UHS first unless you moved a heading). [142]
- The meter is never narrower than its bottom bar needs: the status dots and the ping on its left, everything on its right (the FPS and the odyle energy between them may still be cut off). It widens as the values grow and keeps that width until the meter starts anew (a reset, another map, another history entry, with **Boss battles only** each pull) or the bar's makeup changes. [142]
- The hover texts of **Bottom bar**, of the UHS column and of the tour's UHS step say so in all four languages. [142]

## 20 Dec 2026 · build 141

### In short

- The map now has a zoom of its own for dungeons, 200 m at first: the game's minimap shows dungeons closer than the open world, so your party's icons sat off the game's markers there.
- It switches by itself as you enter or leave a dungeon; the zoom slider and **Fit to minimap** set the zoom of where you are.

### In detail

**Map**
- The game's minimap shows a dungeon closer than the open world: at its farthest zoom it spans about 200 m across its width in a dungeon, 299 m in the open world. The map used 299 m everywhere, so in a dungeon every mark sat at about two thirds of its distance from you and your party's icons were off the game's markers; their directions were right. [141]
- The map now keeps a second zoom for dungeons, 200 m at first, also in an updated install, and switches to it by itself as you enter a dungeon and back as you leave. The zoom you had stays the zoom everywhere else: the open world, towns, the Abyss, arenas, battlefields and Nightmare. [141]
- The zoom slider under **Calibrate** sets the zoom of where you are, kept once let go; in a dungeon its row reads **Dungeon zoom**. **Fit to minimap** keeps its zoom for where you are too, and without dots it takes 200 m in a dungeon; the frame's place, size and stretch stay the same for both. [141]
- If you use the game's closer zoom steps, set the slider to match: a dungeon's minimap has two, the second about 100 m across. [141]
- The hover texts of the zoom and of **Fit to minimap** say so in all four languages. [141]

## 19 Dec 2026 · build 140

### In short

- New setting **Add overview sum row** (Settings → DPS meter): a Sum row under the table that adds up everyone in it, every party of a force included.
- **Add party sum rows** now adds the parties' Sum rows only when two parties or more took part, so a single party gets none, in the table and in boss fights; for the total, turn on **Add overview sum row** (in boss fights **Add boss sum row**).

### In detail

**DPS meter**
- New setting **Add overview sum row** under **Settings → DPS meter**, right before **Add boss sum row** and off at first: a **Sum** row at the bottom of the table that adds up every player in it, every party of your force and anyone else the **Statistics scope** lists, whatever the party settings and the sort. Every column shown is added up (Time alive, CP and GS left empty), the aggro, stagger and boss columns as the group's share. [140]
- Its Taken is the column above added up, its UHS and recovery time those of the players whose UHS counted, so they can differ from the bottom bar's **UHS*** and **Rec.*** and the boss Sum row's, which are you and your party's. Hover over its **Sum** to see what it counts. [140]
- It shows live, in history entries and with **Boss battles only**, from two players on, counts as a row for **Visible rows** and hides with the **Dungeon overview**. The boss fights keep their own Sum row (**Add boss sum row**). [140]
- **Add party sum rows** now adds the parties' Sum rows only where two parties or more took part, counted for the table and for each boss fight on its own. Until now a single party got its Sum row too, so a boss fight of that party alone with **Add boss sum row** on showed two Sum rows alike, one under the other. The rest of your force without numbers counts as a party, players outside your party and force don't. [140]
- The hover texts of both settings, of **Visible rows** and of **Statistics scope** say so in all four languages. [140]

## 19 Dec 2026 · build 139

### In short

- Elementalist, Sorcerer and Assassin damage was too low since the game update of 16 Dec: hits of Elemental Fusion, Hellfire - Max and Triniel's Dagger, and skills like them, weren't counted.
- With **All fights**, the meter's time now stops at a dungeon's last boss once the game says it's cleared, instead of running on until you leave the map.

### In detail

**DPS meter**
- Since the game update of 16 Dec, nearly all of Elemental Fusion's damage (Elementalist), the second hit of Triniel's Dagger (Assassin), extra hits of Hellfire - Max (Sorcerer) and a few hits of other skills come as effects that the overlay's game data (from 18 Nov) doesn't list as damage, and a rule from build 18, which kept Benevolence's stamina out of the damage, left them out: about 7 % of all players' damage in the recordings since. Such hits now count as damage when their skill deals direct damage. In one boss fight they were 6 M of the boss's 62.7 M HP, a fifth of one player's damage; with them, the damage on the boss adds up to its HP, and the damage of the two players checked matches what the game showed within 0.2 % (their DPS can still read up to 1.5 % lower, as the game seems to time each damage dealer from their own first hit). Benevolence's stamina and the flat self-heals of defensive skills still don't count. [139]
- The full damage shows in every view: the table, the boss fights and their list, the details and their skills, MVP, the personal bests, the group DPS, the DPS check, the damage taken, the recovery time and the PvP death recap. History entries saved before keep their numbers; their playback, which replays the fight, counts these hits too. [139]
- With **Settings → DPS meter → Meter records** on **All fights**, the time in the bottom bar now ends at the last hit once the game says the dungeon is cleared, which it does right after a dungeon's last boss, and the per-second values go by that time. Until now it ran on until you left the map, which put the whole map's DPS and HPS about 10 to 12 % low. It still runs on between pulls, and a later hit on the same map takes it on to that hit. [139]
- The dungeon's history entry keeps the time up to the last hit too. Maps that never say they're cleared (Nightmare and tiered dungeons, the open world) and **Boss battles only** are as before. [139]
- The time's hover text in all four languages says so. [139]

## 18 Dec 2026 · build 138

### In short

- Every feature but the DPS meter has a switch at the top of its settings tab: disabled, its button leaves the meter's title bar, it closes and does no work in the background, and scenes and the tutorial leave it alone.
- A new install starts with the skill monitor, the PvP death recap, Players in sight, the MVP frame, the twin library and the rotation explorer disabled; an update keeps everything as it was.
- The map's switch can be **Auto**, as on a new install: enabled while you play a Cleric or a Chanter.
- New setting **Direction arrows and distances** under **Settings → General**: on **Auto**, as on a new install, the arrows and distances show only while you play a Cleric or a Chanter.
- A frame's **Enable** row in its settings tab is now called **Shown**.

### In detail

**Settings**
- New switch at the top of the settings tab of every feature but the DPS meter, **Enabled** or **Disabled**: the group frame, the skill monitor, the fight graphs, the Hidden Cubes, the pet farming frame, the map, the PvP death recap, Players in sight, the MVP frame, the twin library, the player history (with the player recap) and the rotation explorer. It stays at the top while the page scrolls. [138]
- Disabled, the tab shows only the switch, and the feature's name greys in the **Frames** column, still opening its tab; its rows under **Visuals**, **Audio** and **General** (**Clickable without focus**, the group frame's loot bag) hide as well. Its settings stay as they are for when it's enabled again. [138]
- A frame's own row that opens and closes it, until now **Enable**, is now called **Shown**, so it reads apart from the new switch. [138]
- The map's switch goes through **Auto**, **Enabled** and **Disabled**: **Auto** enables the map while your character is a Cleric or a Chanter. Until the overlay knows your class, it goes by the one you played last, which the settings now keep. [138]
- New setting **Direction arrows and distances** in **Settings → General**, above **Use momentum**, also in the group frame's tab above **Direction arrow**: **Auto**, **On** or **Off** for the arrows and distances of the group frame, the pet farming frame, the Hidden Cubes and Players in sight. **Auto** shows them while your character is a Cleric or a Chanter, whose many heals and buffs give the overlay your position all the time; the game sends that of other classes only now and then. The frames' own settings for them still apply, and the map and the order by distance don't go by it. [138]
- A new install starts with the skill monitor, the PvP death recap, Players in sight, the MVP frame, the twin library and the rotation explorer disabled, and the map and the direction arrows on **Auto**. An install that's updated keeps every feature enabled and the arrows **On**, as before. [138]
- The hover texts of the new settings, of **Shown**, of a scene's frames and of the arrows' sides in all four languages say so. [138]

**DPS meter**
- A disabled feature's button leaves the title bar, and its frame or window closes at once. Enabled again, a frame comes back as its own switch left it; the twin library, the player history and the rotation explorer stay closed until opened. [138]
- With fewer buttons in the title bar, a width set with the meter's grip still never goes under the width the meter starts with. [138]
- With the twin library disabled, the details' **Digital twin** tab hides, and nobody is looked up, neither you at the start nor your group. [138]

**Scenes and workflows**
- Scenes keep **Open**, **Folded** and **Closed** and switch no feature: they, their shortcuts and the workflows leave a disabled feature alone, its frame as it is. Its row in a scene shows greyed and keeps the scene's choice; saving the scene again keeps what it had for it. [138]

**In the background**
- A disabled feature does no work: no personal bests for the fight graphs, no loot bag for the group frame, no MVP picks or pictures, no player history runs and no twin look-ups. A player history run still on as it's disabled ends there, kept as far as it went; twin look-ups still waiting are dropped, and one already running finishes. The skill levels seen in boss fights are still kept for the twin library. [138]

**Tutorial**
- The tour leaves out the steps of a disabled feature (the group frame's three, the skill monitor's, the fight graphs' and the twin library's), and its step on the title bar's buttons says that a disabled feature has none there. While it runs, the switches take no clicks, as its end puts the frames back as they were. [138]

## 17 Dec 2026 · build 137

### In short

- The meter's history entries now follow **Dungeon overview** and **Boss fight list** too; until now they always showed the table and the list.
- With **Dungeon overview** off, a history entry shows its boss fight in the table's place; one without any boss fight keeps its table.

### In detail

**DPS meter**
- **Dungeon overview** and **Boss fight list** under **Settings → DPS meter** now apply to the meter's history entries as to the live meter. Until now a history entry always showed the table of the whole map and the list of boss fights, whatever the settings. The bottom bar still counts the whole map, and the fight graphs still offer every pull. [137]
- With **Dungeon overview** off, a history entry shows its boss fight in the table's place: the newest fight of a boss still in its target status bar, else its last pull. An entry without any boss fight keeps its table, as there's nothing to show in its place. [137]
- The tour's example entry keeps its table and its list whatever the settings, as the tour points at them. [137]
- The hover texts of both settings in all four languages say so. [137]

## 17 Dec 2026 · build 136

### In short

- The list of the map's boss fights under the meter's table has its own setting, **Boss fight list**, right below **Dungeon overview**: hide the table, the list or both.
- The player recap can leave out your force's other parties and the join requests: turn off **Force members** or **Join requests** under **Settings → Player history**.

### In detail

**DPS meter**
- New setting **Boss fight list**, right below **Dungeon overview** and shown at first: the folded list of boss fights under the table, the map's pulls besides the one shown above it. Hidden, the live meter leaves it out, with **All fights** and **Boss battles only** alike; with **Boss battles only** it holds the pull's other boss fights, and with the **Target status bar** off the pull itself. The boss fights are still kept: a history entry still shows the list, and the fight graphs still offer every pull. [136]
- Each hides on its own: with the table hidden, the boss fight section shows with the list of the map's other pulls under it; with the list hidden, the table and the boss fight section show as usual, without the list; with both hidden, the boss fight section shows alone. [136]
- The hover texts of both settings in all four languages say what each hides. [136]

**Player recap**
- Two new settings under **Settings → Player history**, in the recap's section right below **Enable**, both shown at first: **Force members**, the players of your force's other parties, and **Join requests**, the players asking to join your group finder listing. Like the recap's other settings they're faded while the recap is off. [136]
- Hidden, **Force members** leaves the force's players and their line out, so the recap lists only your own party, which keeps it short in a big force; hidden, **Join requests** leaves that part out. Your party is always listed. The recap follows a switch at once, and the player history keeps everyone as before. [136]
- The hover texts of both settings in all four languages say what each shows and that the player history stays as it is. [136]

## 17 Dec 2026 · build 135

### In short

- The meter can show the boss fight in place of its table of the whole map: turn off **Dungeon overview** under **Settings → DPS meter**, and the boss fight going on shows instead, or the last one until the next pull.
- With it off, before the map's first boss pull a short line says there's no boss fight yet.
- The meter's history entries, its bottom bar and the fight graphs stay as they were.
- The player history counts a dungeon as cleared when its last boss falls, also when the game skips its "dungeon cleared" message, as it did twice after the Season 2 update.
- Running the same dungeon again right away, in a new copy of it, adds a new run to the player history; until now those runs were missing.
- The overlay reads the messages the game's Season 2 update renamed or changed: players who leave your party lose their blue ring on the map again, and map changes no longer write a warning to the log.

### In detail

**DPS meter**
- New setting **Dungeon overview** under **Settings → DPS meter**, right below **Meter records**, shown at first: the table of everything since you came onto the map or the last reset. [135]
- Hidden, the live meter with **All fights** shows the boss fight section in the table's place: the boss fight going on, or the map's last pull until the next one, however it ended and with or without the **Target status bar**; a boss in the target status bar still brings up its own newest fight. Before the map's first pull, a line says **No boss fight yet since the map change or reset** where the table was. [135]
- Only the live meter changes: a history entry shows the table as ever, and with **Boss battles only** the table is the boss fight anyway. The bottom bar and the history still count the whole map, the fight graphs still offer every pull of the map, and a fight's rows, sorting and columns work as before. [135]
- The setting's hover text in all four languages says what it hides and what still counts the whole map. [135]

**Player history**
- A dungeon run (on the maps 600000–699999) is cleared when the game says so, and the game says so twice: at the moment the last boss dies, and again a few seconds later. Until now the overlay knew only the later message, which the game sometimes skips since the Season 2 update (twice on 16 Dec 2026), and such a run stayed **Not cleared**. It now takes either; the first came at every clear in all the recordings. A cleared run's time now stops at the last boss's kill. Runs already in the history stay as they are. [135]
- Going into a new copy of the same dungeon, as a group does when it runs it again right away, starts a new run, and a run still open in the old copy is kept as you leave it. Until now the overlay went by the map alone and kept no run for the later copies (three on 16 Dec 2026). Respawns and teleports inside the same copy don't end a run, as before. [135]

**Season 2**
- The game's Season 2 update (before 16 Dec 2026) renamed the message that you've arrived on a map. The overlay found each arrival anyway, by the position the game announced for it, and wrote a warning to app.log each time; it reads the message by its new name again. [135]
- The party list the game sends when someone leaves your party has a new part since Season 2, which the overlay misread, so players who left your party weren't noticed: they kept their blue ring on the map. Leaves are noticed again. [135]
- The message the game sends as a skill's cast ends has one more byte since Season 2, so the overlay couldn't read it. It's read again, as the overlay goes by it to match a small share of heals and hits to their cast. [135]
- The message naming your own skills was renamed by Season 2. It's read again: it finds you for the meter when the overlay starts after you logged in, at a training dummy, before the game has named you. [135]

## 16 Dec 2026 · build 134

### In short

- The settings window has a column of its own for the frames and windows, headed **Frames**, beside the other tabs.
- Every tab still shows at once without scrolling. The settings window is wider by that column but shorter than before, and frames added in later versions no longer make it taller.
- A frame's gear still opens its tab.

### In detail

**Settings**
- The tabs of the frames and windows have a column of their own, headed **Frames**, beside the other tabs: **DPS meter**, **Group frame**, **Skill monitor**, **Fight graphs**, **Hidden Cubes**, **Pet farming**, **Map**, **PvP death recap**, **Players in sight**, **MVP**, **Digital twin library**, **Player history** and **Rotation explorer**, in that order. **General**, **Hotkeys**, **Scenes**, **Workflows**, **Visuals**, **Audio** and **System** stay down the left; a thin line parts the two columns. [134]
- Both columns always show, so every tab is still one click away without scrolling. The frame column, the taller one, is shorter than the page beside it, so the window is as tall as the page again: about 80 pixels shorter than before, when the tabs down the left made it taller, and a new frame's tab no longer adds to its height. It's wider by that column, about 150 pixels. [134]
- A frame's gear opens its tab as before. [134]

## 16 Dec 2026 · build 133

### In short

- The map can draw your party by HP, the one with the lowest HP on top: **Lowest HP on top** under **Settings → Map**, on at first while you play a Cleric.
- A party member low on HP gets a pulsing red ring on the map instead of the blue one: **Low HP ring**, below 50 % of their HP at first.
- Two new meter columns, **CP** (combat power) and **GS** (gear score), off at first: turn them on under **Settings → DPS meter → Main window metrics**, and click a heading to sort the meter by it.
- Point at a player's name in the meter to see their combat power and gear score.
- The player history shows the server in a column of its own, and a click on any heading sorts the list by it, a second click the other way round; the order is kept for the next start.
- The player history and the player recap frame each have a gear now. Both open the new settings tab **Player history**, where each has its own scale and opacity.

### In detail

**Map**
- New setting **Lowest HP on top** under **Settings → Map**, right after **Party and force**: your party's members are drawn over each other by their share of their HP, the lowest on top, the next lowest under them and so on (equal shares by rank and distance, as before), all of them over your force's other members, who keep their order by rank and distance. An enemy whose last aimed skill went at you still comes over everyone. A click goes through **Auto**, **On** and **Off**; **Auto** (at first) is on while your character is a Cleric, as the recovery time column's **Auto** goes by your class. The row reads **Auto**, **On** or **Off**, and its tick shows whether the order applies now. **Off** draws your party and force as before. [133]
- New slider **Low HP ring**, right after it: a member of your party whose HP is below that share of their max HP, or who is dead, has a red ring round their icon instead of the blue one, in the group frame's low-HP red, as wide as **Ring width** sets and with the same dark edge. From 0 to 95 % in steps of 5, 50 % at first; at 0 it reads **Off** and no ring turns red. Your force's other members and anyone who left your group never get one. The map follows the slider as you move it, and it's kept once let go. [133]
- The red line pulses once a second, fading to about a third and back, while its dark edge stays. It steps with the map's frames: while a red ring shows, the map is drawn anew at each of them (**Map frame rate**, 10 a second at first); without one, no more often than before. [133]
- Both go by your party's HP as the group frame has it, read only while the map shows your party and force and one of the two is on. A member whose HP hasn't come on this map yet counts as full and is never red, as the group frame's grey HP from before this map isn't used. With **Boss battles only**, HP is recorded only during a boss fight, a pause included until its boss is dead or back at full HP: before the map's first fight and between fights no ring is red and your party is drawn in its usual order, and as the next fight starts, a member's HP from the end of the last one counts until their HP comes again. Both change only how the map draws the players it already draws, so no one new shows, and never anyone in stealth. [133]

**DPS meter**
- Two new columns, hidden at first: **CP**, each player's combat power as **Players in sight** writes it (such as 192k or 1.2M, rounded down), and **GS**, their gear score as a whole number; "–" while not known. Turn them on under **Settings → DPS meter → Main window metrics**, where **CP (combat power)** and **GS (gear score)** follow **DPS alive (damage per second alive)**. The columns come right after **DPS alive**, before **Boss**, in the table and every boss fight; with a column order you dragged before, they come last, to be dragged where you like. Each one shown widens the meter, as the other columns do. [133]
- A click on their heading (or **Combat power** and **Gear score** under **Sort By**) sorts the meter and every boss fight by it, the highest first and "–" last. A party's **Sum** row and a boss fight's leave both empty, so with **Group rows by party** the parties then follow each other by their damage. The sort is kept by name, and an older version of the overlay doesn't know these two: with the meter sorted by one of them, it would start with every setting at its default and save over yours. [133]
- A member of your party or force shows what their group data sent last (about every 2 seconds, the values the group frame shows), anyone else, one who left your group too, what they had when they last came into sight (in battlefields the game seems to even out the combat power, as many players there share one), and you what the game sends about you: your combat power at log-in and whenever it changes, so an overlay started in the middle of a session shows "–" until then, and your gear score at log-in and with each map change. [133]
- Hovering a player's name and class, in the table and in a boss fight's rows, shows their combat power in full and their gear score, as hovering a member's HP bar in the group frame does; "–" stands for a part not known, and with neither known there's no hover text. Hovering needs the overlay's focus or the meter's hand, as on every frame. [133]
- History entries keep the values known when they were saved: yours, and everyone else's from when they came into sight, your group's too (their group data isn't kept). Entries saved before this version have no gear score ("–"). [133]
- A player's gear score comes in the message with which the game shows them to you, beside their stats, where the overlay finds it by its shape: each of the 766 such messages of a group member, in 20 of the 73 recordings, held exactly the gear score of their group data. Yours comes with your character at log-in and at each map change (in all 150 of these in the recordings), your combat power in a message of its own that the game sends at log-in and with each change (229 in 35 recordings). These places may need a check after a game update. [133]

**Player history**
- The server has a column of its own now, right of **Character** (it stood after the name); hovering a server shows its whole name, as hovering a name does. [133]
- Every heading sorts the list with a click, as in the meter and **Players in sight**: **Character** from A (then by server), **Server** by the server's name from A (then by character), **Last played** the newest first (as at first), **Runs** and **Cleared** the most first (ties the last played with first), **Note** the players with a note first, by their note from A, then the rest the last played with first. A second click on the same heading turns the whole list round; an arrow beside the heading the list goes by shows which way. The order is kept for the next start. [133]
- The **Sort by** box above the list is gone, so the search box takes the whole width. The headings' hover text says what a click does; **Cleared** keeps its own. [133]
- A gear in the title line, left of the hand and like it shown only while the overlay has focus (and gone while the window is folded), opens **Settings → Player history**, where the window now has its own **Scale** and **Opacity**, 100 % at first. [133]

**Player recap**
- A gear in the title line, first of its buttons and like them shown only while the overlay has focus, opens **Settings → Player history**, whose second section is the recap's; it's gone while the frame is folded, as on the other frames. [133]
- The frame now has its own **Scale** (50 to 200 %) and **Opacity** (20 to 100 %), 100 % at first, as the other frames have. [133]

**Settings**
- New tab **Player history**, between **Digital twin library** and **Rotation explorer**, which both gears open: the player history's **Scale**, **Opacity**, **Clickable without focus** and **Title line always clickable**, then the player recap's **Enable** and the same four rows of its own, faded while the recap is off. [133]
- **Settings → Visuals** has **Scale** and **Opacity** for the player recap and the player history too, above their **Clickable without focus**. [133]
- Fixed: switching the language with the settings window open listed the player recap's and the player history's rows in **Settings → Visuals** twice, since build 128. [133]

**Texts**
- **Lowest HP on top** and **Low HP ring** with their hover texts; the hover texts of **Party and force**, **Legion rings**, **Ring width** and **Players shown** now name the red ring and the order by HP. The **CP** and **GS** columns' headings, settings rows, sort entries and hover texts, and one hover text for the history's headings in place of the texts of the **Sort by** box. All in four languages. [133]

## 14 Dec 2026 · build 132

### In short

- A boss's copies no longer get boss bars of their own: at Atiel, the last boss of a Transcendence run, extra Atiel bars showed up whenever one of her copies hit someone.

### In detail

**Boss fights**
- Fixed: during her fight Atiel sends copies of herself, with her name and her HP, that the game data files as bosses. With **Statistics scope** on **All** (as at first), each copy that hit a player got a boss bar of its own for 10 seconds: six in a run of 13 Dec, up to four at once. Now a boss gets its bar once a player has hit it, which no one does to the copies; the other scopes already waited for a hit by a player they list. With **All**, a real boss's bar now comes with the first hit on it, instead of as soon as the boss starts fighting. [132]
- While a copy had a bar, the **Boss** column counted its HP as boss HP too, so everyone's share dropped; that's gone with the bars. [132]
- History entries show the bars the same way, also those saved before. [132]

## 13 Dec 2026 · build 131

### In short

- You can now put the meter's columns in any order: drag a column heading sideways and drop it onto another one.

### In detail

**DPS meter**
- Drag a column's heading sideways onto another heading and the column moves there: dragged to the right it lands after that column, to the left before it. Dropped past the last heading it goes last, over the names first. The heading follows the mouse while you drag. [131]
- The new order applies to the main table, every boss fight's rows and Sum rows, and is kept for the next start. A click on a heading still sorts by it; a drag doesn't. To go back, drag the columns back. [131]
- Columns turned off keep their place in the order and come back there. [131]

## 13 Dec 2026 · build 130

### In short

- New meter column **DPS alive**: each player's damage per second over the time they were alive, so dying doesn't pull it down.
- The **Time alive** column now shows the share of the fight after the seconds, like 80 s (40%) in a 200 s fight.

### In detail

**DPS meter**
- New column **DPS alive** (hidden at first): each player's damage divided by their Time alive instead of the whole time. For anyone who never died it's the same as DPS. In the table for what it counts, in each boss fight's rows for that fight; a click on its heading sorts by it, and the Sum rows add it up. "–" while no HP of theirs came, or for no time alive. [130]
- **Time alive** shows its share of the time after the seconds, as the details do: 80 s (40%) in a 200 s fight. The column is wider for it, so the meter makes more room for it. [130]

**Texts**
- DPS alive's column, settings entry, sort entry and hover texts, and Time alive's hover texts naming the share, in four languages. [130]

## 13 Dec 2026 · build 129

### In short

- The player recap frame now also shows players you've played with before who ask to join your group finder listing.
- A dungeon run in the player history now ends when the dungeon is cleared: its time stops there and it's in the history right away, not only once you leave.

### In detail

**Player history**
- A run the game says is cleared ends there: its time stops at the game's word (a few seconds after the last boss falls) and it's kept right away, so it's in the history before you leave. The rest of that visit isn't a run, and players who join you after the clear aren't of it. [129]
- In Nightmare and tiered dungeons, which never say so, a run cleared by its last boss fight's kill now counts its time until that kill, however long you stay after. A run that isn't cleared counts until you leave, as before. [129]
- The runs' column **Time inside** is now **Time**, its hover text says how it's counted. Runs kept before this version keep their time until you left. [129]

**Player recap**
- Join requests to your group finder listing from players you've been in a dungeon with before are listed at the frame's bottom, under a line of their own (**Join requests**), in the order they came, with the same summary as your group's players; click one to open their page in the player history. A request shows while it's open: until the player is taken into your listing, the game answers your accept or decline (when it's the only open request; the game's answer doesn't say whose), or its 20 seconds run out. Requests from players you've never played with aren't listed. [129]

**Texts**
- The join requests' line in four languages; the recap's button hover text names them. [129]
- The player history's note and empty list say runs are kept as a dungeon is cleared or as you leave it; the time column's new hover text, in four languages. [129]

## 13 Dec 2026 · build 128

### In short

- New player history: everyone you've been in a dungeon with, how often, how the runs went and when, with a note of your own on each player.
- New player recap frame: shows which players of your party or force you've played with before, with a short summary and your note.
- Both open from two new buttons in the meter's title bar.
- Scenes saved before keep the two new frames closed: open them and save your scenes again (Overwrite).

### In detail

**Player history**
- A new window, opened and closed by a new button in the meter's title bar (a book with a person, right of the twin library's), that keeps everyone you've been in a dungeon run with. A run is one visit to a dungeon's map, from your arrival until you arrive on another map; teleports and wipes inside don't end it. It's kept as you leave, with every player who was in your party at any time of it, or else in your force, and which of the two they were; a run with no one else isn't kept. Dungeons are the maps 600000–699999, the tiered instances, the Abyss Corridor and Nightmare. The history starts empty with this version and records while the overlay runs. [128]
- Each run keeps the dungeon, the day and time you arrived, the time inside, the bosses killed of its boss fights (every pull counts, wipes too) and whether it was cleared: when the game said so, which it does after a dungeon's last boss, and in the tiered instances and Nightmare, which never say so, when the run's last boss fight ended in a kill. A run still on when the overlay closes is kept as far as it went. If the game closes while you're inside, the time inside ends when the game last sent anything from there, not at your next login. [128]
- The list shows each player with their server and class, the runs together, how many were cleared, when you last played together and the first line of your note. Search by name or server, and sort by last played (at first), runs together or name. [128]
- A click opens a player's page: server and class, when you first and last met, the runs together (cleared, in your party or only in your force), your note (several lines if you like, kept when you click elsewhere) and every run, the newest first, with its dungeon, start, time inside, result, bosses and whether they were in your party or your force. **Forget this player** (click twice) takes them out of the history and out of every run. [128]
- Like the twin library, it takes clicks while the game has focus at first (its hand), also with settings saved before this version. [128]
- The history is kept in player-history.json next to the settings, and the file as each session found it in player-history.json.bak. A save that fails because another program holds the file for a moment is made with the next change or as the overlay closes. A file that can't be read is kept as player-history.json.unreadable and the history starts empty, so nothing is written over it. [128]

**Player recap**
- A new frame, turned on and off by a new button in the meter's title bar (a person with a tick, right of the MVP frame's). It lists the players in your party or force right now whom you've been in a dungeon with before, your party first and your force under a line of its own, each with server, class, the runs together and cleared, the day you last played together and the first line of your note; hover for the whole note, click to open their page in the player history (a history folded with its eye unfolds). Players you meet for the first time aren't listed; with no one known, only its title line shows. [128]
- It follows your group as players join or leave, and keeps its place, its eye and its hand like the other frames; scenes open, fold and place both new windows too. **Settings → Visuals** has **Clickable without focus** and **Title line always clickable** for both, but no scale or opacity. [128]
- Scenes saved before this version keep both closed, so applying one (also by a workflow) turns the recap off and closes the history until that scene is saved again. [128]

**DPS meter**
- For the two new buttons the meter is 44 px wider at 100 % UI scale wherever its title bar sets the width: with the two columns shown at first it's 530 px wide instead of 486, and 556 px instead of 512 while the tour's "?" is still in the title bar. A meter whose columns make it wider keeps its width. [128]

**Texts**
- The player history, the player recap and their buttons and hover texts, in four languages; the tour's step on the frame buttons names both. [128]

## 11 Dec 2026 · build 127

### In short

- The MVP frame's dodge card is now Most perfect dodges: it counts each dodge that caught an attack at the right moment.
- A player's details show their perfect dodges beside Evade, also in older history entries.
- Invincible in the details now counts only invulnerability skills and immune phases, no longer the hits a perfect dodge caught.

### In detail

**MVP frame**
- The card **Dodged the most attacks** is now **Most perfect dodges**: it counts a player's dodges that caught at least one attack at the right moment, each once, however many hits it caught (up to 123 in the recordings), in place of the attacks on them the game marked as evaded, which no longer count. The game tells such a hit by the short invulnerability that every class's dodge skill gives: in 71 recordings, 6,376 of the 7,171 hits on players that found them immune came during it. [127]

**Player details**
- The damage tiles get **Perfect dodge** after **Evade**, and the skill table a **Perfect dodge** column after **Evade**: under **Incoming** the player's own perfect dodges, under **Outgoing** those of their targets that caught their attacks, as in PvP. It's a count, without a rate. Each dodge counts once, in the row of the first of its hits shown, so the rows add up to the tile; with some attackers or targets picked, only their hits count. History entries saved before this version show them too. [127]
- **Invincible** now counts only attacks on a target that was immune through an invulnerability skill or an immune phase, such as a boss's. A hit a perfect dodge caught still counts as an attack, but no longer as **Invincible**, so **Invincible** and its rate are lower wherever perfect dodges caught hits. [127]
- The playback's list of events names such a hit **Perfect dodge** where it said **Invincible**. [127]

**Texts**
- The card's new name and hover text, the MVP frame's description in its settings, and hover texts for **Perfect dodge** and **Invincible** on their tiles and column heads, in four languages. [127]

## 11 Dec 2026 · build 126

### In short

- When your group forms or you join one and are teleported into a dungeon or a battlefield, the group frame shows your party as soon as you arrive.
- A party member who comes into sight now gets a row in the group frame at once, showing their last known HP in grey until a new one comes.
- Party members on your map no longer drop out of the group frame after two minutes without an HP change.
- Hover a member's HP bar to see their combat power and gear score.

### In detail

**Group frame**
- Right after your group forms or someone joins, a few seconds before the teleport into a dungeon or a battlefield, the game names each member with their ids on the map you're about to enter. The overlay now keeps those messages for that map: your party is in the frame with names and classes from the moment you arrive. Until now the new map's frame started empty, filled up as each member's HP first changed, and showed a member out of sight as "?". A group that already existed gets no such messages; there the frame fills as each member comes into sight or their HP changes. [126]
- A party member who comes into sight is now in the frame at once; until now only once their HP changed or a party list came, as the game sends a member's HP only when it changes. [126]
- Until the game sends a member's HP on the map you're on, their bar shows the HP last known (from the map before, or from the game's party messages) in grey, and hovering it says so; a member of whom no HP is known shows "–". With Boss battles only, the bars stay grey until the map's first pull, as no HP is recorded before it, but they follow the game's party messages. [126]
- A member whose position says they're on your map, in your copy of it, now stays in the frame however long their HP doesn't change; until now anyone without an HP update for two minutes dropped out. A member shown as "?", whom the overlay can't tie to a position, still goes after two minutes, as does everyone until your first map change or teleport after the overlay starts, which tells it your map. [126]
- Hovering a member's HP bar now also shows their combat power and gear score, as the game sends them with the member's position every two seconds, also while the game has focus. [126]

**DPS meter**
- Players of your party and force named in those messages before a teleport have their names, classes and group from the moment you arrive, so the damage they take from then on counts for the recovery time too; and a member whose HP comes before they're in sight is named at once when an earlier message of your party or force named them. Until now both showed a number until they came into sight. [126]

**Party members**
- A member without a legion is now read from the game's join and detail messages, which skipped them until now. [126]

**Texts**
- The hover texts for the combat power and gear score and for a bar from before this map, in four languages. [126]

## 11 Dec 2026 · build 125

### In short

- In a force, a player who fills a free place or is moved to another party after the force formed now gets that party's number in the DPS meter and is grouped with it.
- History entries saved by 1.0.124 now show a player who filled a free place in your party with your party's number.

### In detail

**DPS meter**
- A player who joins a party of your force after the force formed, to fill a free place or moved there from another party, now gets that party's number, in the table and every boss fight, live and in history entries saved from this version on, and **Group rows by party** puts them with it. A player has one row and one number per map, so one who changed parties shows the new number for that whole map, also in its fights before the change; one who changed while away from your map gets it once they are back on it. The game names only the party they join, not its number, so the overlay takes the number it learned when the force formed: started after that, it shows none, as before. Until now such a player got no number (a newcomer to your party stood apart from it) or kept their old party's. [125]
- A member of your party without a number of their own now shows your number and is grouped with your party, also in history entries saved by 1.0.124, which kept no number for a player who filled a free place in your party. [125]

## 10 Dec 2026 · build 124

### In short

- In a force, the DPS meter can show which party each player is in: a small box with the party's number before their class icon (Settings → **DPS meter** → **Party numbers**, hidden at first). The game sends the numbers only when the force forms, so start the overlay before you form or join the force.
- **Group rows by party** puts each party's players together, in the table and in every boss fight, and orders the parties by their sum of the column you sort by: sorted by damage, the party that did the most comes first, even when another party has the top player.
- **Add party sum rows** adds a **Sum** row under each party, like the one under a boss fight's players.
- UHS and recovery time count again for your force's other parties in their own rows, as before version 1.0.123. The bottom bar, a boss fight's **Sum** row and the group's UHS and recovery time in the fight graphs and best runs still count only you and your party.

### In detail

**DPS meter**
- **Party numbers** (Settings → **DPS meter**, hidden at first): in a force, a filled box with each player's party number (1 to 4, as the game numbers the force's parties) before their class icon, yours too, in the table and in every boss fight, live, for earlier pulls and in history entries saved from this version on. Rows without a number keep the box's room while any row has one, so the class icons stay in line, and the meter's automatic width grows by that room. [124]
- The game sends the party numbers only when a force forms, a party joins it or a player is moved to another party, never on a map change, so the overlay keeps each player's number across maps until they leave the force or it ends. An overlay started after the force formed shows none: 6 of the 8 recorded forces were captured that way. [124]
- **Group rows by party** (needs **Party numbers**, off at first): each party's players together, sorted inside the party by the column you sort by as before. The parties follow each other by their sum of that column (by recovery time: the party's UHS ÷ the damage it took while its UHS counted; by **Time alive**: its seconds added up), the highest first, or the lowest when you sort that way; a party without a value (–) goes after the others, and ties go by the party's damage, then its number. So the first party isn't always the top player's. [124]
- Without numbers (an overlay started after the force formed, or a history entry saved before this version), **Group rows by party** puts your party and the rest of your force apart, without a number; outside a force it groups your party. Players outside your party and force come last; on your own nothing is grouped. [124]
- **Add party sum rows** (needs both, off at first): a **Sum** row under each party's players from two players on, in the table and every boss fight, with every column shown added up (Time alive left empty) and the aggro, stagger and boss columns as the party's share. Its **Taken** is the column above added up and its recovery time the party's UHS ÷ the damage it took while its UHS counted, so both can differ from the boss fight's **Sum** row, which stays last and shows the damage you and your party took while your UHS counted. The rest of your force without numbers gets one only while it could be one party (five players at most); players outside your party and force get none. Each **Sum** row counts as a row for **Visible rows**, and a click on one selects no one and opens nothing. [124]
- UHS, and with it the recovery time, count again for every party of your force in their own rows (1.0.123 showed them 0 and –), so each party's **Sum** row has its own. The bottom bar, a boss fight's **Sum** row, the fight graphs' "UHS*", "Taken*" and "Rec.*" and your best runs' group values still add up only you and your party; a best kept live now leaves the other parties out, as a stored run does. History entries saved by 1.0.123 kept no UHS for the other parties: there the **Sum** row of the rest of your force shows –. [124]

**Force members**
- A player named only when their party joins your force or they're moved to another party of it, or in the force's member list, now counts as a member of your force at once; until now they stayed a stranger until your own row of that list came. Every row of the member list is read now (rows of larger parties were lost). Seen only in test captures so far. [124]

**Texts**
- The hover texts of the UHS column and its setting say UHS counts for your force too (the setting's also that the bottom bar adds up you and your party), the one of **Visible rows** that a party's **Sum** row counts as a row, and the one of **Statistics scope** that a party's **Sum** row has that party's own UHS, damage taken and recovery time; the new settings, the party number box and the parties' **Sum** rows have hover texts of their own. All in four languages. [124]

## 10 Dec 2026 · build 123

### In short

- The overlay no longer closes when you resize the DPS meter while it shows a boss bar, or, once you have set the meter's width, when a boss bar changes. Most other errors of that kind in its windows are now noted in app.log, and the overlay goes on.
- UHS and recovery time in the bottom bar, a boss fight's **Sum** row and the fight graphs now always count you and your party, whatever the meter's **Statistics scope** shows, so they tell how well your party is healed; the **Sum** row now shows their damage taken while their UHS counted, which its recovery time divides by.
- The fight graphs' sum line of damage, healing, aggro and stagger now adds up whoever the **Statistics scope** takes in and is named after it; with **Self** it isn't drawn.
- Two new workflow triggers, **you enter a PvP area** and **you leave a PvP area**, for the Abyss, the arenas and the battlefields. **Not in PvP areas** now also covers the arenas, and the Abyss as soon as you arrive. The trigger **you enter a dungeon** now also goes off in the Abyss Corridor.
- With **Boss battles only**, a pull that pauses because nobody hits the boss for 10 seconds, and then goes on, now keeps what happened during the pause, as **All fights** does.
- The game update first seen on 10 Dec once more renamed the packet with which the game says you've arrived. The overlay kept noticing map changes by the position the game announces, and now knows the new name.
- A save of your settings that fails, as OneDrive or a virus scanner holds their file for a moment, is now tried again 10 seconds, 1 minute and 5 minutes later, not only with your next change or when the overlay closes.

### In detail

**Stability**
- Fixed: the overlay could close while the DPS meter showed a boss bar: as you dragged the meter's grip, or, with a width set by the grip, as a boss name's room changed (its HP coming in, another boss's bar showing up). Since build 110 the meter measures its columns after each layout while its width is set, and on its way to its first table it asked every grid for its columns, the boss bar's too. Asked so, a grid without columns sets off a known bug of Avalonia, the library the overlay's windows are built with (issue 13509, still open): its next layout throws, and that ended the overlay. Now the meter asks only its tables, and a name's own text no longer sits in such a grid. [123]
- An error in the work of the overlay's windows, such as laying them out, no longer closes it: the overlay notes it in app.log and lays every window out anew, so none stays stuck, up to 3 times a minute; a fourth within a minute closes it as before. An error while Windows itself resizes a window, or hands it a click or a key, still closes the overlay. [123]

**DPS meter**
- The bottom bar's UHS and recovery time are always those of you and your party now, whatever the **Statistics scope** (Settings → **DPS meter**) lists: with **Self** they're your party's too, with **Force** or **All** they leave the others out. Its DPS still adds up the players listed. [123]
- A boss fight's **Sum** row still adds up the players listed, except UHS, **Taken** and the recovery time: those are you and your party's whatever the scope, as in the bottom bar, and **Taken** is the damage they took while their UHS counted, which the recovery time divides by, so it can differ from the column above it added up. [123]
- In these sums, the fight graphs' "UHS*", "Taken*" and "Rec.*" and your best runs' group values, you count under every id of yours on the map, as in your own row, whatever the scope: also under an earlier one after the game has given your character the next map's id while you're still there, as at a battlefield's end (two recordings have 915,905 and 396,021 UHS of yours on such an id). [123]
- History entries keep their rows' numbers and sum UHS, damage taken and recovery time the same way, by whose missing HP counted in them. Those saved before build 122 don't know who counted when, so there these sums take you and your party for the entry's whole time, with all of their damage taken. [123]

**Fight graphs and best runs**
- The sum line of the damage, healing, aggro and stagger graphs adds up the players the meter's **Statistics scope** takes in, you included: everyone in the fight with **All**, your force with **Force**, your party with **Party**; with **Self** it isn't drawn, as it would only repeat your own area. Until now it added up every player of the pull, whatever the scope. Its legend entry is named after the scope, and another scope redraws the graphs at once. [123]
- The UHS, damage taken and recovery time graphs keep their sum line for you and your party whatever the scope, named **Party**, and so do the overview's "UHS*", "Taken*" and "Rec.*". The legend's hover text says both. [123]
- The group's damage taken ("Taken*" and the **Party** line of the damage taken graph) now leaves out whoever had no UHS in the pull, such as someone whose max HP the overlay doesn't know, as "Rec.*", the bottom bar and the **Sum** row do. [123]
- Your best pull's dotted line shows the group's UHS and recovery time only for a best kept from this version on, and not beside a history entry saved before build 122: only then do both count you and your party alike. [123]

**Workflows**
- Two new triggers, **you enter a PvP area** and **you leave a PvP area**. PvP areas are the Abyss (Chaotic Lower, Middle and Outer Reshanta), the arenas (Fire Temple Arena, Impetusium Arena) and the battlefields (Odyle Shard Cradle; Stormslumber Snowfield and Sandstorm Temple count too, though no recording has been there yet). Like **you enter a dungeon** they go by the map you arrive on: entering when it's a PvP area and the map before wasn't, leaving the other way round. Going from one PvP area straight into another (Lower to Middle Reshanta, the Abyss to a battlefield) sets off neither, nor does a teleport within one. A boss fight that ends with the map comes first, then leaving, then entering a dungeon or a PvP area, so the scene of where you arrive is the one that stays. An overlay started inside the Abyss enters it with the first player the game gives a side (within 2.6 s in the recordings, where the map itself took up to 430 s to be known), otherwise with the first map it knows. The triggers' hover text lists the maps, in all four languages. [123]
- **Not in PvP areas** (the boss fights' workflows) goes by the same maps now, besides a player's side as before: it adds the arenas, the two battlefields not recorded yet and the Abyss before anyone with a side shows up (2 of the 7 boss pulls in the Abyss recordings started that early and counted as outside a PvP area). [123]
- The new triggers are saved by name, as the others are. An older version of the overlay doesn't know them: with such a workflow saved, it would start with every setting at its default and save over yours. [123]
- The trigger **you enter a dungeon** now also goes off in the Abyss Corridor, a solo dungeon: entered from the Abyss, **you leave a PvP area** goes off first, and back in the Abyss **you enter a PvP area** does. The trigger's hover text names it, in all four languages. [123]

**Boss battles only**
- A pull pauses when nobody hits its boss for 10 seconds. Until now the pause counted no hits, healing, HP, deaths or kills, so a pull taken up again missed them. Now it keeps them, as **All fights** does: in the recordings all 35 rows of the 5 pulls taken up again now match **All fights**; before, 9 of them differed in UHS and 6 in the damage taken while counted. [123]
- While a pull is paused, the live meter, the fight graphs, the group frame and the deaths and kills go on counting everything, trash included, until the next pull, a map change or a reset, or until the pull can't be taken up again: once its boss is dead or back at full HP, nothing more is counted, as before this version. A pull that isn't taken up again keeps the history entry it had when it paused, so the entry can show less than the live meter did meanwhile. [123]
- A pull that can never be taken up again doesn't pause but stops counting, as before: a training dummy's, or one of a boss whose code the overlay doesn't know. [123]
- A boss fight left alone for 5 minutes during a pause (its boss alive below full HP) now sets off the workflows for **a boss fight ends** at that moment, as with **All fights**. [123]

**Map changes**
- The game update first seen on 10 Dec 2026 renamed the packet with which the game says you've arrived, as the updates of 11, 18 and 25 Nov and 2 Dec did. The overlay kept noticing map changes since then by the announced position (with a note in app.log each time) and now reads the new name directly. Checked on the two arrivals recorded since the update. [123]

**Settings**
- A save of the settings that fails, mostly because OneDrive or a virus scanner holds settings.json for a moment, is now tried again 10 seconds, 1 minute and 5 minutes after it failed, each time with the settings as they are then. Until now only your next change or closing the overlay saved them again, so a crash in between lost them. A save that works meanwhile, such as your next change's, ends the retries; after the third fails they wait for your next change, whose failed save starts them over. [123]

**Texts**
- The hover texts of the **Statistics scope**, the bottom bar's UHS and recovery time, the **Sum** row and its setting, the UHS column and its setting, the cleric's note and the sum line's legend in the fight graphs say whom they count (the legend's also that with **Self** the damage, healing, aggro and stagger graphs draw none), and the one of **Each party member** (Settings → **Fight graphs**) speaks of the sum line; those of the workflows' new triggers and **Not in PvP areas** name the PvP areas, and the tutorial's workflows step mentions the new triggers. All in four languages. [123]

## 9 Dec 2026 · build 122

### In short

- UHS and recovery time now count only you and your party while they're on your map (in a force, your own party of it): other players (whose HP the game sends in the Abyss and on battlefields), the force's other parties too, and members who left, went to another map or are in another copy of your dungeon no longer add to them.
- The recovery time goes by the damage taken while someone counted: a member who joins brings no damage from before, and one who leaves adds none after.
- The fight graphs and your best runs count the same way, also the group's damage taken in the graphs.
- Best runs kept before this version are no longer a best in the group's UHS or recovery time; their other bests stay, your own UHS and recovery time included.
- History entries saved before this version keep their numbers.

### In detail

**DPS meter**
- UHS counts a player's missing HP only while they're you or a member of your party on your map (in a force, your own party of it; its other parties count like anyone else), so that it tells how well your group is healed. You count throughout (also under an earlier id of yours on the map, after you logged out and back in); a member from the moment the overlay learns they're one until they leave, and again from a rejoin; anyone else never. Until now everyone with a known max HP counted, and in PvP areas the game sends that for everyone in sight (907 players outside the group in one Abyss recording). [122]
- A player the game puts on the id you had on the map before (the overlay keeps you on it until the game names you on the new map) is no longer taken for you or for a member of your party or force, nor carried to later maps as one: they no longer count toward UHS and the recovery time, show in the meter's **Party** and **Force** views or the MVP frame, get the map's blue ring, or are left out by **Leave out party and force** in **Players in sight**. [122]
- Where members are comes from their party and force heartbeats, about every 2 s: on another map or between maps they stop counting until they're back, and so they do in another copy of your map (another run of the dungeon) unless they're in your sight. Your own copy comes with each map arrival; a dungeon reset within one map judges every member anew. [122]
- The recovery time (the rows, the bottom bar and a boss fight's **Sum** row) is now UHS ÷ the damage taken while they counted; the **Damage taken** column still shows all of it. [122]
- With **Boss battles only**, each pull starts with whoever counts at its start, and so does the meter after a reset. [122]
- History entries saved from now on keep who counted when and the damage taken while they counted. Entries saved before keep their numbers, and their recovery time goes by all the damage taken, as then. An older version of the overlay opens the new entries too, but its fight graphs count everyone again and its recovery time divides by all the damage taken. [122]
- Known limits: with the overlay started in the middle of a map, no one is away until the map is known, and members whose spawn it missed get a place only from their next spawn; a member who logs out keeps their last missing HP until they're seen again or leave the group; a channel switch the game doesn't announce goes unseen (members in your sight are never taken for another copy, and the log notes such a switch). [122]

**Fight graphs and best runs**
- The graphs' UHS and recovery time count by the same rule, second by second. The group's damage taken ("Taken*" in the overview, the **Party** line of the damage taken graph) adds up what you and your party took while they counted; each player's own damage taken curve stays whole. A pull that's over is worked out again when who counts in it changes, as its row in the meter is. [122]
- Best runs remember which rule worked them out. A run kept before this version counted more players' missing HP in the group's UHS and recovery time ("UHS*" and "Rec.*"), so it's no longer a best in those (a newer run would beat it there without healing any better), and the runs tables show a dash there, sorted last. Your own UHS and recovery time were worked out the same way then, so they still count, and so do its other bests. A run that was a best only in the group's two goes with your next kill of that boss, unless you stored it. [122]
- The dotted line of your best pull leaves out the group's UHS and recovery time when only one of the two pulls was counted the new way, as their numbers don't compare. [122]

**Texts**
- The hover texts of UHS and the recovery time (the column headings, the bottom bar, a boss fight's **Sum** row and its setting, **Settings → DPS meter → Main window metrics** and the cleric's notes in the fight graphs) say whose missing HP counts, and the recovery time's other texts (its name in that setting, its graph's title, the runs tables' hover and the tutorial) that it divides by the damage taken while it counted, in all four languages. [122]

## 9 Dec 2026 · build 121

### In short

- A player who leaves the map and comes back now stays on one row in the DPS meter instead of showing up twice, with their numbers added up.
- History entries saved before this version still show such a player twice: both rows now get a small number beside the name.

### In detail

**DPS meter**
- The game gives a player a new id when they come back to a map (from another map or after logging out, for example), and the meter counted each id on a row of its own, so one player could show up twice with the same name and their numbers split in two. Now all ids of one character, by server and name, count as one row under their latest id (yours: your current one): damage, healing, shields, damage taken, aggro, stagger, kills, last hits, deaths, UHS, recovery time and **Time alive** (each id up to the next one, so a death on one id ends when they show up on the next), in the table, the boss fights, the details (skills and incoming hits), the MVP frame and the history entries saved from now on. The same name from another server is another player and stays apart (**Server name** under **Settings → DPS meter → Player names** tells them apart), as do a name whose server the overlay doesn't know yet and two of one name and server doing something at the same time; an id the game has since given someone else counts for them. The details' **Buffs** and twin tabs and the fight graphs' HP lines and death and aggro marks still go by the row's latest id alone; the map, the group frame, **Players in sight** and the PvP recap by each player's current id, as before. [121]
- History entries saved before this version keep a player who came back on two rows. Such rows now get a ringed number beside the name, in front of the grave cross: 1, 2 and so on, by the game's ids, which may not match who came first; a hint on the number says why, in all four languages. [121]

## 8 Dec 2026 · build 120

### In short

- A new **Time alive** column shows how many seconds each player was alive. It's off at first: turn it on under **Settings → DPS meter → Main window metrics**, and click its heading to sort the meter by it.
- With **Boss battles only**, a death by the first hit someone takes in a boss fight now counts, and UHS and **Time alive** count from the fight's first moment.

### In detail

**DPS meter**
- New column **Time alive**, off at first (**Settings → DPS meter → Main window metrics**), right after **Deaths**: each player's seconds alive, the same number as **Time alive** in their details (without the share), in the table for what it counts (from the last reset or map change on, the boss fight with **Boss battles only**, or the history entry shown) and in a boss fight's rows for that fight. A dash: no HP of theirs came, or the row covers no time. Its heading sorts the meter and every boss fight by it, the most seconds alive first and dashes last; a boss fight's **Sum** row leaves it empty. It's worked out only while it shows or the meter goes by it, for everyone at once and in the background: live at most every 2 s, for a history entry once, also for entries saved before this version. Its texts come in all four languages. [120]
- With **Boss battles only**, each boss fight now starts with every player's HP as last seen before it (party and force status still showing the HP from before passed over, as for the deaths): someone killed by the first hit they take in it counts as a death there (2 of the 3 such deaths in the recordings; the third was someone the overlay didn't know as a player yet when the fight started), someone already dead when it starts stays dead without a new death, and UHS and **Time alive** count from the fight's first moment; so does effective healing where that HP was a direct update, otherwise from their first direct update in the fight. Someone who dies after the boss died still isn't counted there. The group frame goes on as before, and the PvP death recap no longer takes your HP of 0 at a fight's start for a new death. [120]

## 7 Dec 2026 · build 119

### In short

- The DPS meter shows how often each player died: a grave cross and the count beside their name, as in the group frame. Turn it off under **Settings → DPS meter → Deaths beside the name**.
- A new **Deaths** column, off at first (**Settings → DPS meter → Main window metrics**), shows the same count; a click on its heading sorts the meter by it, the most deaths first.

### In detail

**DPS meter**
- Each player's deaths show beside their name in the meter's rows, a grave cross and the count as in the group frame: in the table for what it counts (from the last reset or map change on, the boss fight with **Boss battles only**, or the history entry shown), in a boss fight's rows for that fight. Only players who died get them, and the name gives way first where room runs out. **Deaths beside the name**, on at first, is under **Settings → DPS meter** right after **Player names**; pointing at the cross says what it counts. [119]
- New column **Deaths**, off at first (**Settings → DPS meter → Main window metrics**), right after **Credited**: its heading sorts the meter and every boss fight by it, the most deaths first, and each boss fight's **Sum** row adds it up. [119]
- A death is a player's HP going down to 0 after it was seen above 0: yours and anyone's in sight with every change, your party's and force's about once a second wherever they are. Party and force status still showing the HP from before (within 2 s of a direct update) is passed over, as for **Time alive**; someone already at 0 when first seen isn't counted, and HP above 0 again makes the next 0 count. NPCs, bosses, training dummies and summons never count, nor does a player the overlay doesn't know yet when they die (right after it starts in the middle of a fight). A death counts in the whole entry and in every boss fight on at that moment (up to a second after its boss died), never in a training dummy pull. With **Boss battles only**, someone who dies after the boss died isn't counted there. [119]
- History entries keep the deaths; entries saved before this version show none. The new texts come in all four languages. [119]

**Group frame, fight graphs and MVP frame**
- The deaths beside each group frame member's name, the fight graphs' death marks and who died in a fight for the MVP frame (last on **Took the least damage**) go by the same rule as the meter's deaths: party and force status still showing the HP from before no longer makes a death of its own. [119]

## 7 Dec 2026 · build 118

### In short

- New **MVP** frame (the trophy in the meter's bar): after each boss fight, who of you, your party and your force took the least damage, dealt the most, dodged the most attacks and traveled the farthest, with their pictures from the official website.
- Scenes saved before keep the new frame closed: open it and save your scenes again (**Overwrite**).
- A player's details now show **Time alive**: how long they were alive in the fight or entry shown, in seconds and as a share of its time.
- Right-click a player in the DPS meter for **Open details in own frame**: their details stay open in a frame of their own, also while the meter shows another entry, and several can be open at once.
- Point at a player's icon on the map to see their name.
- Workflows for boss fights (**Settings → Workflows**) get **Not in PvP areas**, on at first: a boss fight in the Abyss or on a battlefield no longer applies their scene.
- The **Minimize all frames** shortcut now hides the DPS meter instead of folding it; pressed again, it brings the meter back with every frame.

### In detail

**MVP frame**
- New frame **MVP**, off at first: the trophy in the meter's title bar turns it on and off, as does its switch under **Settings → MVP**. After each boss fight that ends (a kill, a wipe or a boss left; never a training dummy) with you or your party or force in it, it shows that fight's title and four cards: **Took the least damage**, **Dealt the most damage**, **Dodged the most attacks** and **Traveled the farthest**. Each card shows first place large with their picture, name and number (e.g. 76.3k), second and third smaller below, and a dash where no one places. Only you and your party and force count, also someone who left your group on that map; strangers hitting the same boss never show, and a boss fight of strangers alone leaves the frame as it was. It shows live fights only: the meter's history doesn't change it, and after a restart it's empty until the next fight of yours ends. [118]
- The numbers are the meter's for that boss fight: damage on the boss, summons included, and all damage taken while the fight ran, shortened to three digits (76.3k) as the meter does with **Compact main numbers** on; for the least damage taken, whoever died in the fight comes after everyone who didn't. Dodges are the attacks on a player the game marked as evaded (immune hits don't count). The distance comes from the positions the game sends of you and your group: your party's about every second or two, your force's while they're in sight, yours with your own auras and now and then otherwise, so it reads short for classes with few auras; steps under 3 m, jumps faster than 40 m/s (teleports) and moves around a death don't count. Each card's title says on hover what it counts. [118]
- The pictures come from the game's official website, by the character number the game sends: asked once per session for you and each party and force member as they join, one at a time with the pause of the twin library (**Settings → Digital twin library**), only for global servers' characters. Without one, the class icon shows. **Pictures from the official website** (on at first, and at hand while the frame is off too) turns them off at once, also those still waiting to be asked. The log never holds names, numbers or addresses. [118]
- The frame has its own tab (**Settings → MVP**), **Scale** and **Opacity** under **Visuals**, its hand, eye and cross like the other frames, a row in every scene, and **Minimize all frames** folds it. Scenes saved before keep it closed. While it's off it reads nothing and asks for no picture, unless one of your scenes shows it: then it still works out every fight, so a workflow on **a boss fight ends** that applies a scene with the frame open shows it after every boss fight (in PvP areas only with its **Not in PvP areas** unticked). Its texts come in all four languages. [118]

**DPS meter**
- A player's details (a click on their row) show **Time alive** in their head, beside the name and on every tab: how long they were alive in what the details cover, the whole entry or one boss fight, live and in the history, in seconds and as a share of that time, e.g. 140 s (70%) for a minute dead in a 200 s fight. HP at 0 counts as dead until it's above 0 again. The game sends the HP of you and anyone in sight with every change, and your party's and force's about once a second wherever they are, so someone outside your group revived out of your sight counts as dead until their HP changes again. A dash: no HP of theirs came. [118]
- A right-click on a player's row (also in a boss fight section) offers **Open details in own frame**: what a left click shows, Time alive and all four tabs, in a frame of their own for the entry the meter shows (live or a history entry) and for the row's boss fight or the whole entry. The frame stays on that entry and player while the meter switches to another entry, goes live or opens another player's details. A live one keeps updating, at most twice a second, and once its scene is over (a reset, a map change, a boss scene archived) it shows the history entry made from it. Several can be open at once, the same row again brings its frame to the front, its cross closes only that frame, and none are kept after a restart. [118]
- The details frames hide and come back with the meter (**DPS meter shown**, a scene, **Minimize all frames**); the meter's eye leaves them alone. They take the mouse as the meter does (its hand and **Title line always clickable**), follow the details' opacity slider, open beside the meter, each a little further out and down, and can be sized by their corner grip while the overlay has focus. The menu entry and the cross's hover text come in all four languages. [118]

**Map**
- Pointing at a player's icon on the map shows their name over it (under it at the map's top edge), as **Players in sight** names them: with **Name visibility** on **Hide**, their class and a number. It works while the game has focus too: the overlay looks where the cursor is, so the map still lets your clicks through to the minimap. Only players the map draws get a name, so never one in stealth. The hover text of **Player icon size** says so, in all four languages. [118]

**Workflows**
- Each workflow for **a boss fight starts** or **a boss fight ends** has a new check box **Not in PvP areas**, ticked at first, also for the workflows you saved before. Ticked, a boss fight in a PvP area doesn't set it off: a map where the game gives the players a side (the Abyss and its boss fights) or a battlefield. A fight's end counts where the fight started. In the recordings the Abyss was known 0.05 s after arriving, long before any boss was hit; an overlay started there knows it within about 2.5 s. A workflow for **you enter a dungeon** has no such box. Its hover text says so, in all four languages. [118]

**Shortcuts**
- **Minimize all frames** hides the DPS meter (as **DPS meter shown** off does) instead of folding it, and folds every other frame as before; pressed again while all are folded, every frame comes back and the meter shows again, also one hidden before the first press. A meter shown in between, by its settings row or at the next start, shows folded, so the next press still brings everything back. The shortcut does nothing while the tutorial runs. Its hover text and that of **DPS meter shown** say so, in all four languages. [118]

## 4 Dec 2026 · build 117

### In short

- The DPS meter can now be hidden, under **Settings → DPS meter → DPS meter shown** or with a scene. The overlay keeps running with its other frames, shortcuts and workflows.
- Scenes can close the meter like any other frame, so one scene can clear the whole screen and another bring everything back.
- Give the scene that brings everything back a shortcut or a workflow: with every frame closed, there is no gear left to click.
- The meter always shows again when the overlay starts. Starting the overlay again while it runs brings the meter back too, so you can't lock yourself out.

### In detail

**DPS meter**
- New setting **DPS meter shown**, on at first, the first row of **Settings → DPS meter**. Off hides the meter; the overlay keeps running: the capture, every other frame, the shortcuts (the scenes' too) and the workflows. On shows it again where it was, folded or not, with its opacity and where it takes clicks as before, without taking the focus from the game. The cross in its title bar still ends the overlay. While the meter is hidden, the row is reached through any other frame's gear. A hidden meter isn't kept: it shows at every start of the overlay. Its hover text says so, in all four languages. [117]
- Starting the overlay again while it runs shows its meter, as switching **DPS meter shown** on does, and the second start ends as before. So with every frame closed, the meter too, and no scene's shortcut or workflow to bring them back, the overlay is still in reach without the Task Manager. A meter already shown stays as it is: folded or not, where it is, taking clicks as before. The hover text of **DPS meter shown** says so too, in all four languages. [117]
- Hidden, the meter closes its ping and FPS graphs and the player details with it, and its taskbar button goes until it shows again. [117]
- The tutorial shows the meter while it runs, also a hidden one, and hides it again at its end. [117]

**Scenes**
- A scene can now close the meter: the **Closed** button in the meter's row of a scene, which the meter didn't have until now. A scene with the meter closed hides it, and one with the meter open or folded shows it again, folded as the scene has it, whether applied in **Settings → Scenes**, by its shortcut or by a workflow. A scene saved (also with **Overwrite**) while the meter is hidden keeps it closed. So a scene with every frame closed, the meter too, clears the screen, and another brings it all back. Scenes saved before keep the meter open or folded, as they were. The hover text of a scene's **Open**, **Folded** and **Closed** says so now, in all four languages, where it said the meter had no **Closed**. [117]

## 4 Dec 2026 · build 116

### In short

- New setting **Use momentum**, off at first, under **Settings → Map** and **Settings → General**. It's only about your own position: until you turn it on, the map and the distances show your position just where the game sends it, so it steps from one update to the next instead of moving on in between.
- With **Use momentum** on, your position moves on between the game's updates as before: at your last speed, and after a dash to where it lands. **Smooth position updates** works only with it and is greyed out while it's off.
- New setting **Smooth player movement**, on at first, in the same places: other players keep moving smoothly on the map and in the distances, by the speeds the game sends. Turned off, they show only where the game sends them.
- New slider **Map frame rate** under **Settings → Map**: how often the map is drawn, from 10 to 60 times a second (10 at first).

### In detail

**Your position**
- New setting **Use momentum**, off at first: one setting, with a row under **Settings → Map** and one under **Settings → General**, each right before **Smooth position updates**. It covers only your own position, everything that moves it on between the updates the game sends: its run-on at your last speed (new in build 114, slowing to a stop since build 115), its glide to each update (**Smooth position updates**, build 115) and your dash's predicted landing (build 114). Off, the map, **Players in sight**, the group frame's distances and arrows and the Hidden Cubes and pet farming frames show your position only as the game sent it; on, all of it works as in build 115. Because it's off at first, your position now steps from update to update until you turn it on. Either way every source of your position that build 114 added stays (skills aimed at you, where the game stops or moves you, where a map change puts you), your position counts as fresh and fades by the age of the last one the game sent, as before, and buff ranges, the history and the check for cubes go by the positions the game sent. Other players' marks don't depend on it: see **Smooth player movement** below. [116]
- **Smooth position updates** now needs **Use momentum**: while momentum is off its rows are faded and take no clicks (the hover text still shows), and it has no effect. It keeps its own setting, on at first, so it works again as soon as momentum is turned on. [116]
- The hover texts of **Use momentum** and **Smooth position updates** say so, in all four languages. [116]

**Map**
- New setting **Smooth player movement**, on at first: one setting, with a row under **Settings → Map** and one under **Settings → General**, each right after **Smooth position updates**. It doesn't depend on **Use momentum** and isn't greyed out while momentum is off. On, other players' marks on the map and their distances in **Players in sight** move on between the positions the game sends by the speeds it sends several times a second, as since build 114. Off, they show only the positions the game sent, and their speed messages are read but not kept, even while the map or **Players in sight** is open; turned on again, the next speed message moves them on. Its hover text says so, in all four languages. [116]
- New slider **Map frame rate** under **Settings → Map**, right after **Rank placement**: how often the map reads your position and the players in sight and is drawn anew, from 10 to 60 times a second in steps of 5; 10 at first, as before. More is smoother, most of all with **Use momentum** or **Smooth player movement** on, and costs more CPU. The map follows the slider as you move it, and it's kept once let go. **Players in sight** still reads ten times a second. Its hover text says so, in all four languages. [116]

## 4 Dec 2026 · build 115

### In short

- The pet ring slider now makes the pets' gold rings on the map thicker instead of larger (**Pet ring width**).
- While you run, the map, the distances in **Players in sight** and the Hidden Cubes frame no longer stand still for a moment once a second: your own position keeps moving between the updates the game sends.
- When you stop or turn, your position can run a little further past you before it settles back.
- **Smooth position updates**, on at first, under **Settings → Map** and **Settings → General**, lets your position glide to each update instead of jumping.

### In detail

**Map**
- **Pet ring size** (new in build 111) under **Settings → Map** is now **Pet ring width**: how wide the gold line of the rings round the pets' creatures is, from 1 to 10 px; 2 at first, as before. The rings keep their hole: at every width the line starts 6 px from the creature's middle, with a dark edge 1 px either side, and grows outward, so the minimap's dot stays visible inside. The map follows the slider as you move it, and it's kept once let go. A size set earlier with **Pet ring size** is not carried over: the width starts at 2 px. [115]

**Your position**
- Your own position no longer stands still between the updates the game sends (about one a second while you run). Until now (new in build 114) it ran on from each update at your last speed for half a second and then stood until the next one, so while you ran, the map, the distances in **Players in sight**, the group frame's distances and arrows and the Hidden Cubes and pet farming frames moved for half a second, stood still for about half a second and then jumped, once a second. Now it keeps full speed for half a second and then slows evenly to a stop a second later, so it is still moving, at about half speed, when the next update comes. In a recording of running in the open world your position stood still 10 % of the running time instead of 44 %, most of what is left in the 2 seconds after a dash (unchanged), and it jumped 2.3 m instead of 4.8 m at the median when the next update came. The price: when you stop or turn it can run up to twice as far past you before it settles back (a second of your speed at most, instead of half a second's), so it runs more than 2 m past you at about twice as many stops in fights and a third more out of fights, checked on the positions from your auras in 66 recordings of a Cleric. As before it runs on only on screen; buff ranges, the history and the check for cubes go by the positions the game sent. [115]
- New setting **Smooth position updates**, on at first: one setting, with a row under **Settings → Map** (after the players' rows) and one under **Settings → General**. When an update of your position comes, your position glides there over 0.3 s from where it showed instead of jumping, on the map and in every distance and arrow (**Players in sight**, the group frame and the Hidden Cubes and pet farming frames). It never glides across a jump faster than anyone moves (60 m/s) or after more than 2 s without an update, so a map change or a teleport with a loading screen still jumps. Checked on the positions from your auras in 66 recordings of a Cleric, your position stood still 27 % of the moving time instead of 42 %, as it also smooths the updates after a dash and below 3 m/s, where it doesn't run on; in the recording of running in the open world 6.5 % instead of 10 %. The price: it lies further off the straight line between the updates (1.4 m instead of 0.85 m at the median in that recording), and when you stop it runs further past you before it settles back: more than 2 m at 28 % of the stops in the 66 recordings instead of 20 %, and 4.3 m or more at one stop in ten instead of 3.3 m. Turned off, your position moves as described above. Like the run-on it is only shown; buff ranges, the history and the check for cubes go by the positions the game sent. [115]

## 3 Dec 2026 · build 114

### In short

- The overlay now knows where you are more often: besides your own buffs, it reads your position when monsters or other players aim skills at you, when the game stops or moves you, and as you arrive on a map.
- With a Cleric's Light of Protection your position comes about as often as before; other classes now get it more often: the map, the distances and the direction arrows some of the time in fights (most of all in PvP) and for a few seconds after each map change.
- While you move, your own position now moves on with you for half a second after each update the game sends (about one a second), and after a dash it shows where the dash lands at once, so the map and the distances jump less.
- Other players on the map and the distances in **Players in sight** move smoothly instead of in one-second steps.
- The map can show only the highest-ranked players when many are around (**Players shown**, 50 at first); enemies targeting you, your party and force and your legion's allies are never left out.
- On the map, enemies targeting you are drawn over everyone, then your party and force, then your legion's allies, then everyone else, the higher rank on top.

### In detail

**Your position**
- Your own position, which the map, the group frame's arrows and distances, **Players in sight**, the Hidden Cubes frame, the pet farming frame, the check for cubes taken out of your range and the group uptime in the **Buffs** tab need, now also comes from what the game sends when a monster or another player aims a skill at you, when a monster's skill effect lands on you, where the game stops you (as when Salvation breaks a knock-back) and where a map change puts you (the spot the game announces for it, sent again with your character), so the map shows right after you arrive, not only after your first buff there. Until now only your own auras gave it. [114]
- Some of these say where you are only to within a few metres: the most common message of a skill aimed at you, one kind of skill effect, and the game's messages when it pushes you around (now also outside a party). They count only while nothing exact came in the last 2 seconds, so they never replace a fresher position from your auras. Three monster skills that aim a few metres beside you are left out. [114]
- What your own skills target, hits, heals and damage ticks on you hold no position of yours and still give none. Where a teleport of yours lands no longer counts as where you are: the game sends it before you get there (a dungeon's teleport device: 25 m ahead); until now it counted while you were in a party. [114]
- Checked on 66 recordings of a Cleric: the positions from a monster's skill aimed at you lay within 2 m of where your auras put you 89 % of the time, those from another player's skill 87 %. With your auras your position is as fresh as before, a little fresher even: at most 2 seconds old 93.0 % of the fight time (92.6 % before) and 72.0 % out of fights (71.9 %). Without auras, at a healer's exposure, it would be that fresh 13 % of the fight time and at most 10 seconds old 35 % (out of fights 5 % and 19 %), where there was nothing before; in PvP, where players aim at you a lot, up to 81 % fresh. [114]
- After a dash of yours, the map, the distances and the arrows put you where it lands right away. The game sends no position for the landing, so until your next one the map showed you where the dash started. Now the overlay takes the dash's direction from the game and its usual length (7 m, 8.8 m for the longer one) from where it started (never from a position of yours more than 2 seconds old), until the first position the game sends at or after the landing (0.45 s after the dash). At that position the map now jumps 1.8 m instead of 6.4 m at the median and 5.6 m instead of 9.9 m in one dash in ten (within 2 m 55 % of the time instead of 11 %), checked on the 1,950 of 2,523 dashes followed by a position of yours. Only the two dashes of a Cleric are known so far; the predicted spot is only shown, never kept for buff ranges, the history or the check for cubes. [114]
- While you move, your own position now runs on after each one the game sends (about one a second): for up to half a second, at the speed and in the direction between it and the one before (not up or down); on the map in tenths of a second, as the other players' marks. So the map, the distances in **Players in sight**, the group frame's distances and arrows and the Hidden Cubes and pet farming frames jump less when the next one comes: by 2.3 m instead of 2.7 m at the median while you move, and by 8.5 m instead of 10 m in one step in ten (in the Abyss 2.5 m instead of 3.8 m at the median). It doesn't run on below 3 m/s (often a stop), above 60 m/s (a teleport), right after a dash of yours (its landing is predicted instead), past where the game stops you or from the looser positions. When you stop or turn it can run a little past you and settle back: 0.1 m at the median, more than 2 m one stop in seven. Your position still counts as fresh by the age of the last one the game sent, and it runs on only on screen: buff ranges, the history and the check for cubes go by the positions the game sent. Checked by replaying 66 recordings of a Cleric. [114]
- The hover texts of the map without a position and of the distance column in **Players in sight** now say where your position comes from, in all four languages. [114]

**Map**
- Other players' marks now move on between the positions the game sends. While a player moves steadily the game sends their position about once a second and their speed 6 to 9 times a second in between, which the overlay didn't use until now; each mark now moves on by that speed for up to 0.15 s after each (about until the next), and a new position always puts it right. At the end of a gap of 0.75 s or more, a moving player's mark was 3.8 m off their next position in big Abyss fights and is now 0.7 m off (within 2 m 94 % of the time instead of 16 %); in dungeons 0.5 m instead of 4.9 m, in battlefields 0.7 m instead of 6.4 m, in the quiet Abyss 0.5 m instead of 6.1 m and in towns 0.6 m instead of 4.4 m (medians). The marks move in tenths of a second, as the map reads the players ten times a second. The distances in **Players in sight** follow them the same way. Players in stealth still never show, and their speeds aren't kept while their stealth runs: they show again where they last stood or moved to. [114]
- One more kind of move message is now read, the one around take-offs and in flight, which the game sends almost only in the Abyss and in towns: 41,360 of them from players in sight in the Abyss recordings, 8 % of the positions there. The map's marks, the distances in **Players in sight** and the group frame follow it, and monsters' moves of this kind count for the pet farming frame and the map's gold rings too. [114]
- New slider **Players shown** under **Settings → Map**, right after **Ring width**: how many players the map draws at most, from 5 to 300; 50 at first. With more players around, only that many of the highest Abyss rank are drawn, a rank not known counting lowest and, at equal rank, the nearer first. Never left out and not counted: enemies whose last aimed skill went at you (the ones **Players in sight** frames in red), your party and force, and your legion's allies (drawn with **Allied players** shown). The map follows it as you move it, and it's kept once let go. **Players in sight** keeps its own **Enemies shown** and **Allies shown**. [114]
- Who is drawn over whom: an enemy whose last aimed skill went at you over everyone, then your party and force, then your legion's allies, then everyone else, enemies and allies alike. A player of your legion on the other side counts as an enemy here and keeps the green ring. Within each, a higher rank is drawn over a lower one and, at equal rank, the nearer player over the farther. Until now allies and your party and force were drawn first and every enemy over them. [114]
- While the map is closed none of it runs, and the other players' speeds are kept only while the map or **Players in sight** is open: with both closed the speed messages are read as before but not kept. Who is drawn, and in which order, is worked out only as the map reads the players, ten times a second; your own position moves on in the same tenths of a second there, so the map is drawn anew for it at most ten times a second, not at every frame of the screen. Replaying the longest dungeon recording (118 minutes) and the biggest Abyss crowd took as long as with build 113 (12.5–12.8 s and about 65.8 s, within the spread of one session), with 4–20 MB less memory allocated. [114]
- The hover texts of **Players shown**, **Enemy players**, **Allied players**, **Party and force** and **Legion rings** say so, in all four languages. [114]

## 3 Dec 2026 · build 113

### In short

- Members of your party and force are now known the moment they come into sight, also when the overlay starts in the middle of a run and for the other party of a force: the map's blue rings, the DPS meter's **Party** and **Force** views and **Leave out party and force** in **Players in sight** know them at once.
- Someone who leaves your party or force stays in the DPS meter for the map where they were with you, boss fights included, but no longer comes along to later maps; on the map and in **Players in sight** they show as anyone else at once.
- The group frame drops someone who leaves at once, and no longer drops members from another server.
- Started in the middle of a run, the overlay can take longer to notice that someone already in sight then has left.
- The group frame can show each member's class icon at the start of their HP bar (**Class icons**, shown at first).
- A grip under the group frame's HP bars makes them wider and taller.
- A second click on the twin library's button in the meter's title bar now closes the library.

### In detail

**DPS meter**
- Party and force members are recognised the moment they come into sight. Every 2 seconds the game sends where each other member of your party and force is, under their character number, and a player coming into sight carries the same number, so the overlay matches the two (only to know who belongs to your group: nothing new is drawn, and nobody out of sight shows anywhere new). Until now a member counted only once the game named them in a party list or a join, which come only when the group changes, or in a status update, which comes only once their HP changes; so with the overlay started in the middle of a run, and for the force's other party, members could count only seconds to minutes after they came into sight. This counts for **Party** and **Force** under **Statistics scope**, the map's blue rings and **Leave out party and force** in **Players in sight**. Checked on the 22 recordings with a party or force (6–29 Nov 2026): 717 of 718 times a member came into sight they counted at once; without the matching 697 of them did, and the others counted 7 s later in the middle case, up to about 7.5 minutes later, or not on that map at all. [113]
- Someone who leaves your party or force stays counted under **Party** and **Force** for the map where they were with you: that map's fights, the boss fights already over included, and the fights saved from it. On later maps they're no longer carried along as a member (until now the overlay counted them there until you switched characters or restarted it), unless they join your group again. [113]
- Members from another server were left out of the party list and of the join and roster rows the overlay reads; they're read now. So are the rows of each party member's details, and a force roster the game sends with fewer rows than it announces. [113]
- Not checked yet: no group message has been recorded since the game update of 2 Dec 2026, so whether it renamed them is open; a party or force that ends without the game saying so (never recorded) is still counted on later maps, as before. [113]

**Group frame**
- Someone who leaves your party is gone from the frame the moment the game says so; until now one could stay up to two minutes. With the overlay started in the middle of a run, one already in sight then can take up to 5 seconds after the party list without them, or up to two minutes when you are the one who leaves the party. A member from another server is no longer dropped when a new party list comes. [113]
- New row **Class icons** under **Settings → Group frame**, right after **Deaths per boss fight**, shown at first: each member's class icon at the start of their HP bar, yours too, once the class is known (from their coming into sight or their skills; yours after your first skill on each map). While a class isn't known its square stays empty, so the names stay in line; the HP fill, the shields and the texts take the rest of the bar. [113]
- A grip under the HP bars, at their right end (their left end with the buffs and debuffs on the left), shown while the overlay has focus: drag it to set how wide and how tall the HP bars are, every row alike, the title line as wide. At least the size they had (180 × 24), at most three times it; the frame's **Scale** under **Settings → Visuals** still scales the whole frame on top. Kept once let go. The texts keep their size; the class icons and the distance boxes grow with the bars, the buffs and arrows don't. [113]

**Map**
- Your party's and force's blue rings now show the moment a member comes into sight, also for the force's other party (see **DPS meter**). Someone who leaves still loses the ring at once, as since build 112; with the overlay started in the middle of a run, one already in sight then may keep it until they come into sight again, also as before. [113]

**Players in sight**
- With **Leave out party and force** on, someone who leaves your party or force is listed again at once, as on the map (and, as there, with the overlay started in the middle of a run, one already in sight then may stay left out until they come into sight again). [113]

**Digital twin library**
- Its button in the meter's title bar (the two people) now closes the library again on a second click, as the rotation explorer's tree does; until now a second click only brought the open library to the front. [113]

## 3 Dec 2026 · build 112

### In short

- On the map, someone who leaves your party or force now loses the blue ring at once and shows like any other player (only with **Allied players** on, which is off at first), also on later maps until they join your group again.
- For now only the map changes: the DPS meter's **Statistics scope** (**Party**, **Force**), **Leave out party and force** in **Players in sight** and the group frame still count someone who left, as before.

### In detail

**Map**
- The overlay now reads when someone leaves your party or force, from four messages of the game: a member leaving the force (from your party or the force's other party), your party's list sent again without whoever left, you leaving your party or being moved to another one, and your force ending. Whoever left loses the blue ring at once, also while still in sight, and from then on is drawn like any other player of your side: only with **Allied players** shown (hidden at first), with the green ring if they're of your legion and **Legion rings** are shown. When your force ends, the members of your own party keep their ring; when you leave your party or are moved to another one, those still in your force keep theirs. [112]
- This holds on later maps too, also where the overlay still remembers them as a member: met again, they have no blue ring until the game names them a member of your party or force once more (in the party list, a join, a status update or the force's roster), which brings the ring back at once. A switch to another of your characters forgets who left, as it forgets your group. [112]
- Checked on the 22 recordings with a party or force (6–29 Nov 2026): all 56 leaves were caught the moment they came, the 38 leavers then on the map lost the ring at once (one more, in stealth just then, showed without it once out of stealth), and no one still in your group lost it. Never recorded, so not covered yet: a kick, a leader disbanding the party, a member logging out, you leaving a force while others stay, and whether the game update of 2 Dec renamed these messages; unless the game sends one of the four messages then, the ring stays, as before. [112]
- For now only the map changes. The DPS meter's **Statistics scope** (**Party**, **Force**), **Leave out party and force** in **Players in sight**, the group frame and saved fights still count someone who left as a member, as before. [112]
- The hover text of **Party and force** under **Settings → Map** says so, in all four languages. [112]

## 3 Dec 2026 · build 111

### In short

- The map now shows your party and force too, as green class icons with a blue ring round them (**Party and force** under **Settings → Map**, on at first).
- Players of your legion get a green ring round their icon on the map (allies are drawn there with **Allied players** shown); **Legion rings** under **Settings → Map** switches those rings off.
- New slider **Ring width** under **Settings → Map** for how wide the blue and green rings are.
- New slider **Pet ring size** under **Settings → Map** for the gold rings round the pets' creatures.
- **Pets tracked** and **Time in the frame** are now only under **Settings → Pet farming**, no longer repeated under **Settings → Map**, and can be set there with the pet farming frame off too.

### In detail

**Map**
- New row **Party and force** under **Settings → Map**, right after **Allied players**, shown at first. Your party and force members in sight are drawn as allies, their class icon in green on the dark disc, with a blue ring round the disc, also while **Allied players** is hidden; they get the same arrows up and down and, if shown, their ranks. Allies and your party and force are drawn first, enemies over them. Someone who left your party or force keeps the blue ring until you switch characters or restart the overlay, as the overlay doesn't learn yet that they left. As for everyone on the map, a player in stealth never shows. [111]
- A player of your legion now has a green ring round the disc, in the allies' green, whoever the map draws: allies (with **Allied players** shown), and one among the enemies too (possible in battlefields, where teams can mix). They count as your legion when the game has named both your legion and theirs and the names are exactly alike, and, where both servers are known, they're of your server, as servers can have legions of the same name and the Abyss mixes servers. Your own legion is now read from what the game sends about your character at log-in and on each map change; it was left out until now, so the overlay knew it only after one of your own kills on that map. Started in the middle of a map, the overlay knows it from your next map change on. A member of your party or force keeps the blue ring. Each ring has a 1 px dark edge either side, as the pets' gold rings have, so it reads on light and dark ground, and an arrow or a rank beside a ringed icon keeps its 2 px off the ring. The Players in sight frame stays as it was (no rings there). [111]
- New row **Legion rings** under **Settings → Map**, right after **Party and force**, shown at first. Hidden, no player gets a green ring; who's drawn still goes by **Enemy players**, **Allied players** and **Party and force**, and your party and force keep their blue rings. [111]
- New slider **Ring width** under **Settings → Map**, right after **Legion rings**: how wide the green and blue rings round the players' icons are, from 1 to 8 px; 2 at first. Their dark edge stays 1 px either side, and an arrow or a rank beside a ringed icon keeps its 2 px off the ring at every width. The map follows it as you move it, and it's kept once let go. The pets' gold rings and Calibrate's white rings stay as they were. [111]
- New slider **Pet ring size** under **Settings → Map**, right after **Pet creatures**: how large the gold rings round the pets' creatures are, across, from 8 to 40 px; 14 at first, as large as before. The map follows it as you move it, and it's kept once let go. Calibrate's white rings stay as they were. [111]
- The new rows explain themselves on hover, and the hover texts of **Enemy players** and **Allied players** tell of the rings, in all four languages. [111]

**Pet farming**
- **Pets tracked** and **Time in the frame** are now only under **Settings → Pet farming**; their copies under **Settings → Map** are gone. They now sit right under the frame's on/off row, so they can be set with the frame off too, as they decide which pets' creatures the map rings and for how long. They work as before. [111]

**DPS meter**
- With **Legion name** shown (**Settings → DPS meter → Player names**), your own name now has your legion after it too, as the other players' names have theirs, from your log-in or next map change on; until now only after one of your own kills on that map. [111]

## 2 Dec 2026 · build 110

### In short

- The DPS meter's corner grip now sets its width too: drag it sideways for the width, up or down for the height. A double-click makes both automatic again.
- **Players in sight** now always lists an enemy who targets you (the red frame), even when more enemies are in sight than **Enemies shown**.
- On the map the arrows beside Hidden Cubes and players are larger, and a player's is now green up or red down like a cube's. Two new sliders under **Settings → Map** set how large the cubes' diamonds and the arrows are.
- The map can show each player's Abyss rank in short on their icon, such as 3★ or 6, below the icon or where you choose (**Ranks on player icons**, off at first).

### In detail

**DPS meter**
- The grip in the meter's corner now sets how wide the meter is as well as how tall it may grow, and the cursor over it is a corner's instead of up and down. A drag sideways sets the width, a drag up or down the height. Each counts once the drag went 4 px that way, and while you drag the meter shows the new size. When you let go, the width is kept if the drag went at least a third as far sideways as up or down, and the height if it went at least a third as far up or down as sideways: so a drag sideways leaves an automatic height automatic and one up or down leaves the width as it was, even when your hand drifts a little, and a diagonal drag sets both. A double-click on the grip makes both automatic again, as the note under **Visible rows** now says too. The meter can be as wide as you like, but never narrower than its title bar's buttons need (464 px at 100 % UI scale, 490 px while the tour's "?" is still there), nor than its shown columns as wide as they are laid out, with 90 px beside them for the names (a row's margins, the class icon and a few letters, which scroll). A width you set stays as columns come and go and scales with the UI scale, like the height. Growing upward, with the grip at the top left, a drag to the left widens the meter to the left and its right edge stays. The grip's hover text says so, in all four languages. [110]

**Players in sight**
- An enemy whose last aimed skill went at you, the one with the red frame, is now always listed. With more enemies in sight than **Enemies shown**, each such enemy past that number takes the place of the last listed enemy who doesn't target you, and the lines keep the order of the column you sort by; with more of them than **Enemies shown**, the first of them in that order. Until now, sorted by rank, an enemy attacking you in a crowd of higher ranks could be cut off, red frame and all. The head still counts every enemy, and allies are listed as before. The hover text of **Enemies shown** says so, in all four languages. [110]

**Map**
- The arrows up and down beside the Hidden Cubes and the players are half as large again, 12 px wide instead of 8, and a player's is now a cube's green arrow up or red arrow down instead of white. Each sits 2 px off the cube's diamond or the player's disc, on its right, and on its left at the map's right edge as before. Two new sliders under **Settings → Map**, after **Player icon size**: **Cube icon size** sets how wide the cubes' gold diamonds are corner to corner, from 8 to 40 px (12 at first, a touch larger than the 11.3 px before; a Large Hidden Cube's stays 1.4 times as large), and **Arrow size** how wide the arrows are, the cubes' and the players' alike, from 8 to 32 px (12 at first). The map follows them as you move them, and they're kept once let go. The hover text of **Enemy players** and those of the new rows say so, in all four languages. [110]
- New: **Ranks on player icons** under **Settings → Map** (hidden at first) adds each player's Abyss rank in short to their icon: an officer's stars such as 3★, a soldier's number such as 6, and for the four highest ranks a short form of the name in your language (SC, C, M and G in English, for Supreme Commander, Commander, Marshal and General); nothing for a trainee or a rank that isn't known. It's white with a dark edge, so it reads on any ground, and gold for an enemy of a rank Players in sight alerts you of (**Alert from**), as that frame shows them; its text is half the icon size, at least 9 px. **Rank placement** puts it below the icon (at first), above it, or left or right of it, 2 px off the icon's disc, or on top of it; beside the icon it moves to the other side where the map's edge would cut it off, and an arrow on the same side goes outside it. As in Players in sight, the rank names are our reading of the game's data and not confirmed yet. [110]

## 2 Dec 2026 · build 109

### In short

- **Players in sight** now puts the highest Abyss ranks first at first. A click on **Dist.** still sorts by distance, and the frame keeps your choice.
- An enemy who attacks you out of stealth now gets the red frame as soon as they show, from the skill that breaks the stealth, not only from their next one.

### In detail

**Players in sight**
- At first the frame now sorts by Abyss rank instead of distance: the highest rank first, players whose rank isn't known last, and of the same rank the nearest first. A click on **Dist.** sorts by distance as before, a second click the other way round, and the frame keeps your choice. The hover texts of **Rank** and **Dist.** and the description under **Settings → Players in sight** say so, in all four languages. [109]
- An attack out of stealth is now framed from the skill that ends the stealth. The game sends that skill a few milliseconds before it ends the stealth (0–36 ms before, in all 28 attacks out of stealth in the recordings), so the overlay holds it, for 0.1 s at most, and frames the attacker as they show again; until now the red frame came only with their next aimed skill. An aimed skill while hidden that the stealth's end doesn't follow within 0.1 s still never shows, and nothing of a player shows while they're hidden. [109]

## 2 Dec 2026 · build 108

### In short

- New frame **Players in sight**, on and off with the new radio-wave button in the meter's title bar (off at first): the players the game shows around you, enemies on top and allies below, with class, name, Abyss rank, combat power and distance. Click a column's head to sort by it; nearest first at first.
- A bar behind each player shows how much of the damage you took they did, a line at the bottom adds it all up, and a red frame goes round an enemy whose last aimed skill went at you.
- A sound and a line in the frame when a high-ranked enemy comes into sight (3★ Officer and up at first), and when an enemy you could see goes into stealth in sight, with their class only, never where. Players in stealth are never listed, drawn or followed.
- The map frame draws enemy players as small red class icons, and allies as green ones if you turn them on, with an arrow when they stand above or below you. You can set the icon size.
- The PvP death recap now adds up all the damage you took under its players.
- In the Abyss the overlay now knows each player's side as they come into sight. Before, enemies there counted as your side until they fought you or your group, which could mix up the skill monitor's buffs and debuffs from anyone.

### In detail

**Players in sight**
- New frame **Players in sight**, turned on and off with the new radio-wave button in the meter's title bar (a dot between two pairs of arcs, right after the PvP death recap's tombstone) or under **Settings → Players in sight**; off at first. It lists the players in sight that the game shows you, **Enemies** first, then **Allies**; each section's head counts all of them, such as "Enemies · 12", and the frame lists as many as you set: **Enemies shown** 1–30 (10 at first) and **Allies shown** 0–30 (5 at first; 0 hides the section). Your party and force are left out at first (**Leave out party and force**), as the group frame shows them. Like the other frames it has its place, size and opacity (also in **Settings → Visuals**), its gear, hand, eye and ×, and its row in the scenes; folded with the eye it keeps its width and its gear. Scenes saved before this build count it as closed, so applying one turns the frame off until that scene is saved again. The tour's step on the frame buttons names it too. [108]
- Each line shows the class icon, the name (as the meter shows names; with **Name visibility** on Hide, by class and a number that stays with the player on that map), the Abyss rank, the combat power as the game sends it with the player (such as 192k or 1.2M, rounded down), their share of the damage you took and the distance in whole metres, coloured by the group frame's distance marks. The distance needs your own position, as the map does (a Cleric with Light of Protection has it all the time, other classes only for a few seconds after a buff of their own): it fades while that's a guess, and without it it's empty and lines sorted by distance stand in no particular order. **Direction arrows** (off at first) adds the group frame's 3D arrow to each line. Players already in sight when the overlay started show once they come into sight again; in battlefields, some of those around you as you arrive show only once the game sends them anew (up to about two minutes later in the recordings). [108]
- Sorting goes by distance, nearest first, at first. A click on a column's head (**Name**, **Rank**, **CP**, **Dmg**, **Dist.**) sorts by it, a second click the other way round, as in the meter: names A to Z, rank and combat power highest first, damage most first; the head the lines go by shows the arrow, and ties go nearest first. The frame keeps your choice. Clicking a head and hovering need the overlay's focus or the frame's hand, as on every frame. [108]
- The rank comes with each player as they come into sight, as a number from 1 (the highest) to 19, which the frame names Supreme Commander, Commander, Marshal, General, 5★ to 1★ Officer, Soldier 1 to 9 and Trainee ("–" without one). All 14,783 player spawns in 24 recordings carried it, but which number is which rank isn't confirmed yet: these names are our reading of the game's data. Hovering a rank shows its number, and sorting goes by the number, so it holds either way. Rank and combat power change only when the player comes into sight anew; in battlefields the game seems to even out the combat power, as many players there share one. [108]
- The bar behind a line compares the players' damage on you: full for whoever of the players in sight did you the most, in the colour of their class, as the meter's bars go by its top row. **Dmg** is the player's share of all the damage you took, NPCs' included, and a line at the bottom of the frame adds that up: **Damage taken**. All of it counts as the PvP death recap counts, up to now: by its **Damage counted**, since your HP was last full at first (empty again once it's full) or the last 10, 20, 30 or 60 seconds, never from before your last respawn and at most the last minute; a summoned creature's damage counts for its owner. The **Damage counted** row is in **Settings → Players in sight** too, so it can be set with the recap off: one setting, in both frames' tabs. While you're dead no damage shows (the recap shows your death). With **Boss battles only** on, the damage counts only during boss fights, and a death between them goes unseen. [108]
- A red frame round a line, as the group frame puts round a member a boss targets: that enemy's last aimed skill went at you, and they haven't switched target since. It comes as the skill starts, in the recordings a median 0.3 s (at most 2.7 s) before it hit, and goes when they target someone else or no one, leave sight or die, or you change maps. It's no early warning, and area attacks or skills aimed at a player beside you don't light it, though the bars show those players: in the recordings it framed the attacker before the first hit in 16 of 25 attacks, 14 of 17 in the smaller fights and 2 of 8 in a crowd at a PvP boss. An attack out of stealth is framed from the attacker's next aimed skill on, as the one that ends the stealth comes while they're still hidden. Only enemies get it: an ally's aimed skill at you is a heal or a buff. [108]
- A player in stealth (Shadow Walk, Shadowstep's stealth, a Ranger's Stealth, or the Stealth of a hide-and-seek event, not seen yet) has no line and no red frame and isn't counted in the heads, from the moment the game says so until it says the stealth ended, or at the latest 2 s after its duration (3, 10 or 20 s) if that never comes; one without a duration until the game ends it or they leave sight. Players who come into sight already stealthed are left out too, until the game ends the stealth or its whole duration and 2 s have passed from that moment, which errs on hiding. Damage they did meanwhile counts in their bar once they show again (the game showed you those hits). This goes for your party and force too, if you list them; the group frame shows them as before. [108]
- Who's an enemy: in PvP areas such as the Abyss the game sends each player's side as they come into sight, and the frame goes by it once the overlay knows yours, which it takes from a party or force member, from at least two players of your server who agree, or else as the other side of a player who fought you or your group. Checked on five Abyss recordings: none of 4,673 player spawns went to the wrong side, and a player of your server came into sight within 0.4 s of each of the 10 map arrivals. Elsewhere, and until then, a player counts as an enemy if they're of the other faction or once they fought you or your group; battlefields send no side either, and their teams can mix factions, so there an enemy of your faction counts as an ally until they fight you or your group (no red frame, alert or stealth note before that), and a teammate of the other faction outside your party or force counts as an enemy. [108]

**Alerts**
- **High-rank alert** (on at first): when an enemy of the rank set under **Alert from** or higher comes into sight, or out of stealth into sight, the alert sound plays and a line at the top of the frame names them for 6 s with their rank and distance, such as "Ranger 2 (General) came into sight · 48 m"; of several at once, the strongest, then the nearest. **Alert from**: General and up (about 2 % of the 1,777 enemy characters in the recordings), 5★ Officer and up (about 7 %), 3★ Officer and up (about 18 %, at first), 1★ Officer and up (about 36 %) or every enemy. One sound every 5 s at most, so a group coming into sight sounds once; each enemy once per map; none while you're dead, so an enemy still there when you respawn sounds then. Enemies of that rank or higher show their rank in gold. **Alert sound** picks the sound (the clean sonar at first), **Alert volume** sets how loud (0–200 %) and **Play alert sound** tries it. [108]
- **Stealth in sight** (on at first): when an enemy you could see (listed, or one past **Enemies shown**) goes into stealth anywhere in sight, a line at the top of the frame says so for 6 s with their class only, such as "An enemy Ranger went into stealth in sight", and the stealth sound plays: **Stealth sound** (knock at first), **Stealth volume** and **Play stealth sound**. It says nothing about where they are or which way they face: only that moment, which the game showed you too. The overlay never follows a stealthed player. None while you're dead; in the recordings an enemy went into stealth in sight up to 0.67 times a minute in the Abyss and up to about twice a minute in battlefields, where the frame notes only those it counts as enemies. When the alert sounds at the same moment, only the alert plays, and the stealth sound never cuts the alert's off. [108]
- Both work while the frame is on, folded too. Their nine rows are in **Settings → Players in sight** and in its part of **Settings → Audio**, and each explains itself on hover, in all four languages. [108]

**Map**
- New under **Settings → Map**: **Enemy players** (shown at first) draws each enemy player in sight as their class's icon in red, **Allied players** (hidden at first) each other player of your side in green, both on a small dark disc (a dot while the class isn't known). Your party and force are left out, as the minimap marks them, and players in stealth never show. A white arrow up or down beside an icon: they stand more than 3 m above or below you. **Player icon size** sets the icons' size, from 12 to 40 px (22 at first). Enemies and allies go as in Players in sight, which needn't be on; in battlefields, whose teams can mix factions, an enemy of your faction counts as an ally until they fight you or your group (green, or not drawn while **Allied players** is hidden), and a teammate of the other faction as an enemy. [108]

**PvP death recap**
- A line under the players adds up all the damage counted, players' and NPCs': **Damage taken**, the sum the players' shares are of. The hover text of **Damage counted** now says that Players in sight counts the same way, and the row is in that frame's tab too. [108]

**Skill monitor**
- In PvP areas such as the Abyss the skill monitor goes by the side the game sends too (see **Players in sight**): with **Buffs from anyone** or **Debuffs from anyone** on, an enemy counts as the other side from the start. Before, it went by faction there as well, but both sides in the recordings were of one faction, so an enemy counted as your side until they fought you or your group, and for the skills the game data labels both a buff and a debuff, or neither, buffs and debuffs from and on such an enemy could be taken the wrong way round. [108]

**DPS meter**
- For the new button the meter is 22 px wider at 100 % UI scale wherever its title bar sets the width: with the two columns shown at first it's 464 px wide instead of 442, and 490 px instead of 468 while the tour's "?" is still in the title bar. A meter whose columns make it wider keeps its width. [108]

## 2 Dec 2026 · build 107

### In short

- The game update of 2 Dec once more renamed the packet with which the game says you've arrived. The overlay kept noticing map changes by the position the game announces, and now knows the new name.
- The new **Large Hidden Cubes** show in the Hidden Cubes frame under their own name and on the map with a larger diamond. They have a sound of their own, the new **Triple blip** at first, on or off with your sound for a new cube until you switch it yourself.
- The sound for a new Hidden Cube can now be any alert sound, with a volume of its own, under **Settings → Hidden Cubes** and **Settings → Audio**. Until you change it, it's the blip as loud as before.
- **Fit to minimap** now also finds the minimap when monsters crowd round you on it, as in Black Claw Village, and it does its analysis in the background, so the overlay keeps running meanwhile.
- Folding the Hidden Cubes or the pet farming frame with its eye no longer brings the × under your mouse: the frame keeps its width and its gear, so a second click on the eye unfolds it.

### In detail

**Map changes**
- The game update of 2 Dec 2026 renamed the packet with which the game says you've arrived, as the updates of 11, 18 and 25 Nov did. The overlay kept noticing map changes since then by the announced position (with a note in app.log each time) and now reads the new name directly. Checked on the two arrivals recorded since the update, a log-in and a teleport. [107]

**Hidden Cubes**
- New with the game update of 2 Dec 2026: **Large Hidden Cubes**, which take 5 keys to open. The game announces them as it does the others, within the same range, and the overlay now lists them too: in the Hidden Cubes frame their line says **Large Hidden Cube**, in all four languages, nearest first among the others. On the map their gold diamond is 1.4 times as wide, with the same rim, and fades the same way while the cube is out of your range; the arrow up or down beside it keeps the same gap to the diamond. [107]
- The sound for a new cube can be chosen now. Under **Sound for a new cube**, **Cube sound** picks it: the blip at first, the chime, knock, the new triple blip, pling, one of the two sonars or one of your own, which the alerts share; **Add from file…** makes a new one the cube sound. **Cube volume** sets how loud (0–200 %) and **Play cube sound** tries it. Settings saved by an earlier version keep the blip at the boss alert's volume, which the cubes played at until now; the boss alert's **Volume** no longer changes it. [107]
- A new Large Hidden Cube has a sound of its own: **Sound for a new large cube** turns it on or off, **Large cube sound** picks it (the new **Triple blip** at first), **Large cube volume** sets how loud (at first as loud as the cube sound) and **Play large cube sound** tries it. Until you switch it yourself, it's on or off with **Sound for a new cube**, so turning that on later sounds a large cube too; once switched, it stays as you set it. Off, a new Large Hidden Cube plays no sound, not even the cube's. [107]
- One sound at a time: when a Hidden Cube and a Large Hidden Cube show up at the same moment, only the large cube's sound plays (the cube's, with the large cube's sound off). A Hidden Cube that shows up while the large cube's sound is still playing gets none, as it would cut that off; the frame lists it as usual. [107]
- The eight rows are in **Settings → Hidden Cubes** and in the Hidden Cubes part of **Settings → Audio**, and each explains itself on hover, in all four languages. [107]

**Map**
- **Fit to minimap** now also finds the minimap when monsters' dots crowd round your disc and hide its edge, as they did in Black Claw Village; before, it found no minimap there. It then goes by the four thin edge lines round the minimap's map area alone, if all four are in the read, and checks that your disc's edge, or monsters' dots on it, shows where those lines put the disc: four such lines without your disc are no minimap, and a window of the minimap's shape or a round icon in a box beside the minimap isn't taken for it. [107]
- A crowd round you could also make it take a circle through the monsters' dots for your disc and lay the frame a few pixels off; it goes by the edge lines then too. Checked on drawn minimaps so far, at 100, 125 and 150 % and with your disc's edge hidden all round: the frame came out within 1 px. [107]
- Fit now does its analysis in the background, so the overlay keeps running meanwhile. Finding the minimap by your disc takes as long as before; by the edge lines alone, or finding no minimap, about three times as long: up to about 0.4 s for a read as large as a whole 4K screen. Drag the frame meanwhile and it still lands on the minimap; close it meanwhile and nothing changes. [107]

**Frames**
- Folded with the eye, the Hidden Cubes frame and the pet farming frame now keep their gear, as the group frame does, and their width, so the eye stays under the mouse and a second click unfolds the frame again. Before, the frame narrowed as it folded: the eye moved away from the mouse, and where the title line set the frame's width (the Hidden Cubes frame without cubes, the pet farming frame in German with distance and arrow off) the × came to where the eye had been, so a second click closed the frame. [107]
- The Hidden Cubes frame is now as wide without cubes as with them, as the pet farming frame has been since build 102. [107]

**Sounds**
- New built-in sound **Triple blip**: the blip's two rising notes and a third, higher one 0.15 s after the second, 0.65 s in all. It's in every alert sound list (the boss alert's, the pet farming frame's and the two of the Hidden Cubes), and the large cube sound at first, no other alert's. The lists' hover texts name it, in all four languages. [107]

**Pet farming**
- **Time in the frame** (new in build 106) shows its minutes in the interface's language, such as 5분 in Korean and 5 分鐘 in Chinese; English and German read 5 min as before. [107]

## 2 Dec 2026 · build 106

### In short

- New setting **Time in the frame** for the pet farming frame, under **Settings → Pet farming** and on the **Map** tab: how long a pet stays listed after its count last rose, from 1 to 60 minutes, 5 at first as before.
- Digital twins: with **Use last battle's skill levels**, a fight played with another stigma setup no longer gets the website's stigmas added on top. The website's stigmas that fight didn't show now read 0, with the website's level under the name.
- The settings gear of the DPS meter and of the group frame is now in their title bars, so every frame's title line ends with the same buttons in the same order: gear, hand, eye, ×. The meter is a little wider for it.
- The gold line at the skill monitor's right end is the grip that sets how many skills fit in a row. Hovering it now says so; it no longer shows while the frame is folded, and it no longer covers the edge of the ×.

### In detail

**Pet farming**
- New slider **Time in the frame** in **Settings → Pet farming**, right under **Pets tracked**, and again under **Settings → Map**, below its **Pets tracked**: how long a pet stays in the frame after its count last rose from your own or your group's loot, from 1 to 60 minutes. It's 5 at first, as before, also with settings saved by an earlier version. A pet keeps its place while its count keeps rising within that time; after a longer gap it leaves the frame and comes back at the bottom with its next rise. Its creatures' arrows, the frame's sound and the gold rings on the map follow the same time. A change applies at once, also to the pets counted so far. The description at the top of the tab now says "in the time set below (the last 5 minutes at first)", and the slider explains itself on hover, in all four languages. [106]

**Digital twins**
- With **Use last battle's skill levels** on (as at first), a fight that shows a stigma the website's setup doesn't use now counts as fought with another skill setup: each stigma the website's setup uses (equipped there above level 0) that the fight didn't show reads 0, in italics, with the website's level under the name, such as "Website: 20". Before, the website's levels filled these in, so a twin could show more stigmas with levels than can be equipped at once, such as four at 20, one at 15 and one at 10. Hovering such a stigma shows the skill's numbers for levels 1 to its highest, why it reads 0, with the fight's date and time, and the website's level. This goes for the library's **Twin** tab, a player's **Digital twin** tab in the details and the library's **Comparison** tab, which compares it as 0 and shows the same hover text. [106]
- A stigma counts as shown when the fight sent its level or its hits gave its range. One of the website's stigmas that was in the fight's setup too but sent neither, say because it was never cast, can't be told from one left out, so it reads 0 as well. A fight that shows only stigmas of the website's setup, or none, changes nothing, and neither do a player's own snapshots compared with each other, which go by the website's levels as before; with the setting off, all levels are the website's. The setting's hover text explains this, in all four languages. [106]

**DPS meter**
- The gear that opens the settings moved from the bottom bar's left end into the title bar, left of the hand as on every frame: the title bar now ends with the minimize button, the gear, the hand, the eye and the ×. The gear always shows, also while the meter is folded or the game has focus, and with **Title line always clickable** on (as it is for the meter at first) a click on it opens the settings while the game has focus too, like the minimize button, the eye and the ×. The bottom bar's status lights, ping, FPS and odyle energy now start at its left end. [106]
- For the extra button the meter is 26 px wider at 100 % UI scale wherever its title bar sets the width: with the two columns shown at first it's 442 px wide instead of 416, and 468 px instead of 442 while the tour's "?" is still in the title bar. A meter whose columns make it wider keeps its width. [106]

**Group frame**
- The gear that opens **Settings → Group frame** moved from its own line under the members into the title line, left of the hand: gear, hand, eye, ×, as on the other frames. As before, it shows only while the overlay has focus. It stays while the frame is folded, like the meter's gear: hiding it would move the hand, the eye and the × a button to the left as the frame folds. Without the gear's own line the frame is a line shorter. [106]

**Skill monitor**
- The gold line at the skill monitor's right end, shown while the overlay has focus, is the grip that sets the frame's width, that is, how many skills fit in a row. Hovering it now says so, in all four languages. It no longer shows while the frame is folded with the eye, as there's nothing to size then. It also lay over the right end of the ×, where a press started sizing the frame instead of closing it: the title line now ends where the grip begins, so its buttons sit a little further left. [106]

## 2 Dec 2026 · build 105

### In short

- New on the map frame: **Fit to minimap**, under Calibrate's zoom and stretch. Lay the frame roughly over the game's minimap, at about its size, and click: the overlay looks at the screen there once and lines the frame up with the minimap by itself, its place, size and zoom. Nothing it sees is kept or sent.
- With your position known and four or more monsters spread round you, it measures the zoom on their minimap dots, so it also fits a minimap you zoomed in the game. Otherwise it takes the minimap's default zoom, and says so.

### In detail

**Map**
- **Fit to minimap**, a button under Calibrate's zoom and stretch. Drag the frame roughly over the minimap and size it to about the minimap's size, with all of the minimap in sight and no other frame on it, and click. The overlay reads the screen under the frame's map and half the map's size round it, once. Windows leaves the frame itself out of that read (from Windows 10 2004 on; on older Windows the frame is hidden for a moment and blinks once). It finds your disc, then the thin edge lines round the minimap's map area, and lays the frame's map over that area. Place, size, zoom and stretch (100 % both ways) are kept at once and replace what you set by hand. The pixels stay in memory only and are never saved, logged or sent. [105]
- The zoom is measured on the minimap's dots when your position is at most 2 s old (the map not faded) and at least 4 dots match monsters in sight, spread at least 10 m east-west and north-south and close to their monsters (within 1 px on average and 2 px each, at the game's UI scale 1). So it also fits a minimap you zoomed in the game. Otherwise it takes the minimap's default, 299 m across its width. A line under the button says which, and on how many dots. If no minimap is found, the line says so and nothing changes. **Calibrate**'s tooltip now mentions the button. [105]
- Checked on five screenshots of the minimap, also resized to 125 and 150 %: the edge lines came out within 1 px. On drawn minimaps the zoom measured on the dots came out within 0.5 % of the zoom they were drawn at. The analysis takes about 5 to 30 ms, up to about 55 ms for the large minimap at the game's UI scale 1.5. [105]

## 2 Dec 2026 · build 104

### In short

- New frame: the **PvP death recap** (the tombstone in the meter's title bar). After you die it shows which players took your HP, with the skills that hurt you most and the debuffs they put on you, and how many seconds you lasted. It counts the damage since your HP was last full, or that of the last 10 to 60 seconds, as you choose, and stays until 30 s after you respawn (10 to 60 s in its settings).
- While the overlay has focus, the map frame's title line and corner grip now sit on the same dark backdrop as the other frames, and its edge is easier to see. The map itself stays see-through. Folded, the frame keeps the width you dragged it to.
- Calibrate on the map frame no longer rings the small Shadow Spiders, which have no dot on the minimap.
- Two new built-in alert sounds, **Sonar (clean)** and **Sonar (a bit dirty)**. Neither is the default for anything.
- The pet farming frame's sound now starts off. If yours was on, it stays on until you switch it off under **Settings → Pet farming**.

### In detail

**PvP death recap**
- A new frame, off at first: the tombstone in the meter's title bar (after the map's) turns it on and off, and it has a settings tab of its own. After your death it lists the players who did you the most damage (3 at first, 1 to 5), each with their class icon, their name as the meter shows names and their share of all the damage you took; under each, their skills that did you the most damage (5 at first, 1 to 10) with the damage of each, and the debuffs they put on you. On top: how long you lasted from the first hit of the skills shown. [104]
- What counts, as **Damage counted** in its settings says: the hits on you since your HP was last full (at first; at most the last 60 seconds), or those of the last 10, 20, 30 or 60 seconds before your death; never from before your last respawn. Changing it counts a recap that's showing anew. A hit counts only up to the HP you had left, so the killing blow's overkill doesn't count, nor do hits after your death. Hits count before your shields, as the meter counts damage; damage over time counts for whoever cast it; a summon's hits count for its owner, never for you or your group; monsters' hits count in the total, but monsters aren't listed. A player the overlay knows only by their class (it started with them already in sight) is listed by class and number. A debuff counts when it was on you at some time in that window, so one put on just before a heal to full HP still shows if it lasted into it. [104]
- Hovering a skill or a debuff shows what it does, a debuff's at the level the game sent with it. Like the other frames it isn't clickable without focus at first, so hovering needs the overlay's focus or the frame's hand on. [104]
- It shows from your death until the set time after you respawn (30 s at first, 10 to 60 s), then the frame is its title line alone. Your death and your respawn come from your own HP, 0 and then back above 0, so a teleport doesn't count as a respawn. A map change or a meter reset in between keeps what it shows; your next death takes its place. With **Boss battles only** on, the overlay records nothing between boss fights, so the recap works only during them; when the boss fight ends before you respawn, the set time runs from its end. [104]
- Checked against two PvP recordings with three deaths: every number matched a separate count from the raw packets. [104]
- Like the other frames, it has its place, size and opacity (also in **Settings → Visuals**), its eye, hand and cross, and its row in the scenes; folded with the eye it keeps its width, like the map frame. Scenes saved before this build count it as closed, so applying one turns the recap off until that scene is saved again. [104]

**Sounds**
- Two built-in sounds join the chime, knock, blip and pling in the boss alert's and the pet farming frame's sound lists: **Sonar (clean)** and **Sonar (a bit dirty)**, a soft ping on D6 (1,173 Hz) that shimmers, holds for a third of a second and fades away over about 2.5 s. They were made after the sonar in a song, which turned out to be no tone but a narrow band of noise: the clean one from many close sines, the other as a noisy bell. They ship inside the program as WAV files and aren't the default for anything. [104]

**Pet farming**
- The sound when a creature comes into sight is off at first. A settings file keeps what it was saved with, so an install that had it on keeps it on until you switch it off under **Settings → Pet farming**. [104]

**Map**
- While the overlay has focus, the title line and the corner grip sit on the dark backdrop the other frames have then, and the edge is a light line with a dark one inside, so it shows on bright and dark ground alike. The map between them stays see-through, and nothing moves: the marks are where they were. While the game has focus, the frame looks as before. [104]
- Folded with the eye, the frame keeps the width the corner grip gave the map instead of shrinking to its title. [104]
- **Calibrate** leaves out creatures the game sends as level 1: the Shadow Spiders, for which the minimap shows no dot. In 63 recordings they always came as level 1, and every other monster as level 13 or more. The level comes from the packet a creature comes into sight with; where that packet has another layout (bosses, eggs, objects), the level stays unknown and the ring stays. The spiders still count for everything else, such as naming the corpse you loot. [104]

## 1 Dec 2026 · build 103

### In short

- The pet farming frame now lists only pets fed by your own loot or your group's. Opening a chest no longer fills it with nameless pets, and other players looting near you no longer get in the way, unless they're in a group and the overlay hasn't seen you in one.
- The game update of 25 Nov once more renamed the packet with which the game says you've arrived. The overlay kept noticing map changes by the position the game announces, and now knows the new name.

### In detail

**Pet farming**
- A pet comes into the frame, with its arrow, its sound and its ring on the map, only when its count rose right after a pickup of your loot: a drop the game names as your character's, or your group's (any group you've been in this session), whoever picked it up. Points that come without such a pickup still count towards the levels but bring no pet in, even when someone else happens to pick up loot at that moment: a chest (all its pets at once, 5 points an item) or boss loot that goes straight into the bag. So a chest no longer pushes the pets you farm out of the list. Your character's number comes from the packet the game sends at log-in and on every map change, your group's from the party list, which comes when a party or force forms. Other players looting at the same moment no longer keep the frame from learning which creature fed your pet. Until the overlay knows your number, for example when it starts in the middle of a session, any player's loot counts as yours, as before, and until it has seen a party list of yours, any group's loot does. The description at the top of **Settings → Pet farming** now says so, in all four languages. [103]

**Map changes**
- The game update of 25 Nov renamed the packet with which the game says you've arrived, as the updates of 11 and 18 Nov did. The overlay kept noticing map changes since then by the announced position (with a note in app.log each time) and now reads the new name directly. Checked against all 58 recordings: each of the 58 arrivals since the update came with exactly one such packet, and it never came at any other time. In a force, a member status packet could also repeat the announced position just before the arrival and be taken for it, with a needless note in app.log; the overlay no longer looks at it for that. [103]

## 1 Dec 2026 · build 102

### In short

- The pet farming frame no longer shows a message while it has no pets, only its title line. Which pets it lists is now explained at the top of **Settings → Pet farming**.

### In detail

**Pet farming**
- Without pets the frame is its title line alone: the text "Pets whose count rose in the last 5 minutes show here." is gone, and the frame stays as wide as it is with pets. The description is now at the top of **Settings → Pet farming**, saying "show in the frame" instead of "show here", in all four languages. [102]

## 1 Dec 2026 · build 101

### In short

- New setting **Pets tracked** (1–16) in **Settings → Pet farming** and **Settings → Map**: the frame keeps only that many pets, those whose count rose last, and the map rings only their creatures.

### In detail

**Pet farming**
- **Settings → Pet farming → Pets tracked** sets how many pets the frame lists at most, from 1 to 16 (16 at first): those whose count rose last, in their order as before; the others leave the frame. Only the creatures of the pets it keeps get its arrows, its sound and the map's gold rings. A pet left out comes back as soon as its count rises again. The same setting is under **Settings → Map** too, so you can change it while the pet farming frame is off. The setting's hover text says so in all four languages. [101]

## 1 Dec 2026 · build 100

### In short

- Hidden Cubes that went out of your range now show faded, in the Hidden Cubes frame and on the map: from then on the game doesn't say whether someone took them.

### In detail

**Hidden Cubes**
- A cube that went out of your range (at about 120 m) now shows faded: its whole line in the Hidden Cubes frame, and its diamond and arrow on the map. From then on the game says nothing more about it, so someone may take it unseen. It shows in full again as soon as the game announces it anew, as you come back within about 110 m; one that's gone is still dropped once your own position has kept it within 100 m for 3 s. The hover text of **Settings → Map → Hidden Cubes** says when and why the diamond fades, in all four languages. [100]

## 1 Dec 2026 · builds 97–99

### In short

- New: the **Map** frame, turned on with the map button in the meter's title bar. Laid over the game's minimap, it puts a gold ring round each creature whose loot counts for a pet in the pet farming frame and a gold diamond on each Hidden Cube, with an arrow up or down beside it when the cube lies above or below you.
- **Calibrate**, the crosshair in the frame, rings every monster in sight in white and shows a zoom and a stretch left-right and up-down: line the rings up with the minimap's white dots once, and the frame keeps its place, size, zoom and stretch.
- The map needs your own position, which the game only sends with your own auras: a Cleric with Light of Protection has it all the time, other classes only for a few seconds after a buff of their own.
- Fixed: a Hidden Cube someone took while you were far away stayed in the cube frame, with its arrow, and on the map. Now it goes once you're back near its place and the game doesn't show it again.

### In detail

**Map**
- New: the **Map** frame, turned on and off with the map button in the meter's title bar (right of the pet farming frame's paw, gold while on) or in its own tab in the settings; off at first. Like the other frames it has the gear (its settings tab), the hand (**Clickable without focus**), the eye and the ×, and scenes keep it like the others. With the new button the meter's title bar is 22 px longer, so a meter with the two columns shown at first is 394 px wide at 100 % UI scale (372 before, 420 while the tour's "?" is still there). [97]
- It's made to lie over the game's minimap: see-through, north up and you in its middle, as the minimap is (it doesn't turn with the camera). It puts a gold ring round each living creature in sight whose loot counts for a pet the pet farming frame lists (pets at max left out), with the minimap's own white dot inside, and a small gold diamond on each Hidden Cube the server announced, up to 250 m away as in the Hidden Cubes frame. Both come from the overlay's capture, so the pet farming and Hidden Cubes frames needn't be open; **Pet creatures** and **Hidden Cubes** in the frame's tab hide either. [97]
- The marks are placed from your own position, which the game sends only with your own auras: a Cleric's Light of Protection renews it every second, other classes have it only in the seconds after a buff of their own. Up to 2 s old it's where you are; up to 10 s old everything shows faded, as a guess; older, nothing shows, and a line in the frame says why while the overlay has focus or you calibrate. The marks move about once a second, as your position and the creatures' places come, so at a run they jump. [97]
- New: **Calibrate**, the crosshair in the frame's title line, gold while on. It adds a white ring round every living monster and boss in sight (by the game data's kind), a cross where you stand, the map's edge and, under the map, **Zoom**: how many metres the map's width spans, 50–1500 m, 299 m at first. To lay the map over the minimap, give the overlay focus and stand still: drag the frame so its map covers the minimap's map area with the cross on your arrow, size it with the grip in its bottom right corner (shown while the overlay has focus), then move **Zoom** until the rings sit on the minimap's white dots. Place, size and zoom are kept as you go. As the zoom counts across the width, a frame sized along with the minimap keeps its scale: at the minimap zoom measured on 1 Dec 2026 the minimap spans 299 m at its small and its largest size alike. Zooming the minimap in the game needs a new **Zoom**. Calibrate ends with another click or when the frame closes. [97]
- New: **Stretch X** and **Stretch Y** under **Zoom** while calibrating. They stretch the map left-right or up-down only, on top of the zoom, from 50 to 150 % (100 % at first), for a minimap whose width and height don't fit the same zoom (after another screen resolution or UI scale in the game, say). Set **Zoom** first, then stretch the way the rings still miss the dots. Kept once let go, like the zoom; a clicked slider moves 1 m or 1 % at a time with ← and →. The rows sit under the map, so the minimap stays in sight while you calibrate. [98]
- New: beside each Hidden Cube's diamond, a small green arrow up when the cube lies more than 3 m above you and a red arrow down when it lies more than 3 m below, as the 3D arrows colour it; none while it's about level. [98]
- The frame's map is 350 × 233 at first (the small minimap's map area as measured), from 80 up to 2000 each way. Its **Opacity**, **Clickable without focus** and **Title line always clickable** are in its tab and in **Settings → Visuals**; it has no **Scale**, as that would scale the map with the frame and undo the calibration. Folded with its eye, it does no work. [97]

**Hidden Cubes**
- Fixed: a cube someone took while you were more than about 120 m away stayed listed, with its arrow, in the Hidden Cubes frame and on the map, as the game says nothing about cubes out of your range. It does tell the overlay when a cube goes out of your range, and it shows each cube that's still there again as you come back within about 110 m. So a cube that went out of your range and hasn't come back by the time your own position has kept it within 100 m for 3 s is dropped. This needs your own position, like the arrows: a Cleric's Light of Protection gives it every second, other classes only in the seconds after a buff of their own. Tried on the recorded play, it dropped only cubes that were really gone. [99]
- Without your own position, a cube now leaves the list 10 minutes after it went out of your range. Before, one still in your range left after 10 minutes too, as if the game would announce it again now and then, which it never does. [99]

**Languages**
- The new texts are in German, Korean and Traditional Chinese too; the Chinese ones name Light of Protection in English, as the game data does there. [97, 98, 99]

## 1 Dec 2026 · build 96

### In short

- New: the **Pet farming** frame, turned on with the paw button in the meter's title bar. It lists each pet whose count went up in the last 5 minutes, with the creature that gave its last point and its count towards the next level, such as 14/25.
- Beside each pet, an arrow and the distance to the nearest creature in sight whose loot counts for that pet, like the group frame's arrows; **Settings → Pet farming** puts them right or left of the name, or turns them off.
- A sound when such a creature comes into sight while none was: the new **Pling** at first, or any other alert sound, with a volume of its own. **Pling** is in the boss alert's list too.
- Fixed: some creatures came into sight without their HP.

### In detail

**Pet farming**
- New: the **Pet farming** frame, turned on and off with the paw button in the meter's title bar (right of the Hidden Cubes' box, gold while on) or in its own tab in the settings; off at first. Like the other frames it has the gear (its settings tab), the hand (**Clickable without focus**), the eye and the ×. With the new button the meter's title bar is 22 px longer, so a meter with the two columns shown at first is 372 px wide at 100 % UI scale (350 before, 398 while the tour's "?" is still there). [96]
- A line per pet whose count went up in the last 5 minutes, in the order they came in: a pet keeps its place while its points keep coming; one without points for 5 minutes leaves and comes back at the bottom with its next point. Each line names the creature that gave the pet its last point, in the interface's language, and its count towards the next level: to 5 for a pet you don't own yet, then to 25, then to 75, and **max** at the last level. Until a creature is known the line says **Pet** with the pet's number. Without pets, a line says what will show. [96]
- The counts come from the list the game sends at every log-in and server change, the points as you pick up the pets' items; at 5, 25 and 75 the pet goes up a level and keeps the points beyond. An overlay started after that list shows this session's points instead, such as +3, until your next log-in or server change. [96]
- Which creatures count for which pet is learned as you play: a point that comes within 150 ms of picking up the corpses of one kind of creature (also group loot a party member picks up) adds that creature to the pet; a pickup of several kinds teaches nothing, the next point will. The overlay keeps this until it closes. [96]
- Beside each line, the distance in gold and the 3D arrow to the nearest living creature in sight of any of that pet's kinds, as the group frame shows its members: from your own position, faded while that's a few seconds old, none without it, and none for a pet at max. Creatures come into sight at up to about 68 m and leave it at about 70 m. In the frame's tab, **Direction arrow** and **Distance** each go right of the name (at first), left of it or nowhere; the name has a fixed width (a long one is cut short), so the frame keeps its width. [96]
- New: **Sound when a creature comes into sight** (on at first). The frame plays its sound when a creature of a listed pet comes into sight while none was; pets at max don't count, and opening the frame or a pet joining the list (with its creatures already standing there) plays nothing. It plays while the frame is folded too, not while it's off. Its sound is the new **Pling** at first, or the chime, knock, blip or one of your own, with its own **Volume** (0–200 %) and **Play sound**, in the frame's tab and in **Settings → Audio**. Its **Scale** and **Opacity**, **Clickable without focus** and **Title line always clickable** are in its tab and in **Settings → Visuals**, and scenes keep the frame like the others. [96]

**Alert sounds**
- New built-in sound **Pling**: two short soft tones going up, in the boss alert's list too. **Add from file…** in either list makes the new sound that list's own; when a sixth sound of your own takes the oldest's place, an alert that had that one plays the chime again. [96]

**NPCs**
- Fixed: creatures that come into sight in the game's longer layout (91 of about 2,000 in two recordings, most of them one flying kind) came without their HP, which then showed only from their first HP change. Their HP is read again. [96]

**Languages**
- The new texts are in German, Korean and Traditional Chinese too. [96]

## 30 Nov 2026 · build 95

### In short

- The rotation explorer now works with your own stats: the game sends them at every map change or teleport, and the explorer uses them instead of the example stats.
- **Save these stats** keeps your stats and skill levels as they are, so your rotations keep their numbers when your gear changes; **Use the game's stats** follows the game again.
- The explorer's damage now matches the game's: the hits of a recorded fight at a training dummy come back within the game's own random spread.
- New row **Power Shards**: the game doesn't send them with your stats, so set it to 0 if you play without them.

### In detail

**Rotation explorer**
- New: your stats from the game. At every map change or teleport the game sends your character's stats (what the stats tab shows, with gear, Daevanion, titles, wings, pets and the rest added in, but without running buffs), and the explorer now uses them for the character the game names. The line above the stats says since when they're in. Until the first map change or teleport with the overlay running, the example stats stay, and the explorer keeps the last stats it got for the next start. A battlefield's stats (the event's, not yours) and a log-in that already has your Light of Protection in are left out. [95]
- New: **Save these stats** under that line keeps the stats as they are now, together with the skill levels the palette shows. From then on new gear and new levels don't move your rotations' numbers; the line says when you saved them, the levels name it on hover, and **Use the game's stats** goes back to the newest ones. Your own changes to stats and levels stay either way. [95]
- How the stats turn into damage was worked out on a recorded fight at a training dummy: your Attack as the damage counts it (the stats tab's, with Weapon Damage Boost on the gear's Attack too, PvE Attack and Front Attack added), Damage Boost and PvE Damage Boost, Critical Damage Boost, the cooldown reduction, Perfect Chance and Double Chance (Smite). Its 377 hits come back within the game's own ±1.4 % spread (0.8 % typical error per hit), and earlier fights in quite different gear within half a percent on average. [95]
- New row **Power Shards** with your stats from the game: they add about 5 % to your pressed skills' hits, not to extra hits, procs, damage over time or summons. The game doesn't send them with your stats, so the row starts at 5.2 %: type 0 if you play without them. [95]
- With your stats from the game the training dummy counts as hit from the front, as in the recorded fight: there 41 % of the hits crit, against 50 % from behind. Smite and Perfect follow your Double Chance and Perfect Chance. [95]
- A rotation exported with your stats from the game takes them along; imported with **Use the file's stats**, they become your saved stats, so the rotation counts as it did for whoever exported it. One exported with the example stats comes in with your own stats from the game and says so: the two don't mix. [95]
- Fixed: Chain of Torment's direct hit counted the damage bonus of the Chain of Torment it lays, about 10 % too much. [95]
- The extra damage of a Critical now grows with your Critical Damage, and Divine Aura's strikes crit with your Critical Damage too (they had a fixed 138 %), Prayer of Amplification's part included. With your stats from the game, Earth's Retribution and Empyrean Lord's Grace come out 0.7 and 1 % below their tooltips, as measured, and Thunder and Lightning, Discharge and Divine Punishment use the new fit's numbers. With the example stats a few numbers move by less than 1 %. [95]

**Languages**
- The new texts are in German, Korean and Traditional Chinese too; **Power Shards** keeps its English name there. [95]

## 29 Nov 2026 · build 94

### In short

- The fight graphs have a grip now, like the meter: drag it to set how tall the frame is. It keeps that height on every tab and for every pull, what doesn't fit scrolls, and a double-click on the grip makes the height automatic again.
- With the new **Direction** setting in **Settings → Fight graphs** the frame grows upward instead, for fight graphs low on the screen: its bottom right corner stays in place, and the grip sits at its top left.
- The fight graphs no longer run off the screen, also without a set height: the frame now ends at the bottom of the screen, above the taskbar (at its top while it grows upward), and its graphs and lists scroll.
- The card with the values under the cursor now sits right by the cursor at every fight graphs **Scale**; above 100 % it drifted away from the cursor, below 100 % it covered it.

### In detail

**Fight graphs**
- New: a grip in the frame's bottom right corner. Drag it up or down to set how tall the frame is: where the meter's grip sets how tall the meter may grow, this one sets the frame's height itself, the same on all four tabs (**Fight graphs**, **Best runs**, **Stored runs** and **Comparison**) and for every pull. What doesn't fit scrolls: on the **Fight graphs** tab the graphs under the overview, on the other tabs their list, which then fills what's left, also past the 420 px it stops at with automatic height (640 on **Comparison**), and on **Fight graphs** and **Comparison** the curves and options on the right too; a short tab leaves empty space below. Switching tabs or pulls, the banner of a new best and the overlay's focus coming and going leave the height as it is. The grip sets the height only: the width still comes from **Scale**, and a new **Scale** sizes the height with the rest of the frame. A double-click on the grip makes the height automatic again: the frame is then as tall as what it shows, as before. The grip shows while the overlay has focus and the frame isn't folded, and a press that only brings the overlay to the front doesn't size the frame. The height goes from the title line with room for what doesn't scroll on the **Fight graphs** tab (the pull's row, a banner and the overview) and a graph's title, up to what the screen has room for, and it's kept for the next start, though not in scenes. [94]
- The lists of **Best runs** and **Stored runs**, and the legends on the right while the grip shows, end a little higher to leave the grip's corner free, so it doesn't cover their scroll bars or boxes; with automatic height the runs tabs are 8 px taller for it. With a height set, the frame keeps it while the game has focus too, when folded graphs and the options hide, so the space they leave, like a short tab's, stays part of the frame: with **Clickable without focus** on, it takes the clicks there that would otherwise go to the game. [94]
- New: **Direction** in **Settings → Fight graphs**, under **Scale** and **Opacity** (not in **Settings → Visuals**): **Grows downward** (at first), as before, or **Grows upward**, for fight graphs low on the screen. Growing upward, the frame's bottom right corner stays put as it grows and shrinks (tabs, pulls, the banner, the overlay's focus, folding, the grip), and the grip sits at the top left of its title line. With a height set by the grip, tabs, pulls, the banner and the focus then leave the title line where it is; with automatic height it moves up and down with what the frame shows. A larger **Scale** widens the frame to the left, as far as the screen's left edge, then to the right. Switching the direction leaves the frame where it is; from then on it grows the new way, so with automatic height a frame cut short by the screen's edge can grow into the room on its other side. Scenes now keep the frame's corner by its direction, as they do the meter's, so a scene saved while it grew the other way puts it in the same spot when it's as tall as it was then, and never past the screen's edge; scenes saved before place it by its top left corner, as they did. [94]
- The frame now stays on the screen, automatic height included: growing downward it's never taller than the room between its top edge and the bottom of the screen, above the taskbar, growing upward never taller than the room between the top of the screen and its bottom edge, and always at least its title line. This changes the frame for everyone: one taller than that ran past the screen's edge before, its last graphs out of reach; now it ends at the edge, and what doesn't fit scrolls. While you drag the frame, its height follows once you let go. A place kept on a screen that's gone since no longer puts the frame off the screen: it then opens centred on the meter, as the first time, and a frame taller than the room there no longer starts with its title line above the top of the screen. [94]
- Fixed: at a **Scale** other than 100 %, the card with the values under the cursor sat away from the cursor. It was placed by where the cursor was in the window as if the frame were at 100 %, so at 150 % it sat too far right and down, by half the cursor's distance from the frame's left and top edges, and below 100 % it slid onto the cursor. It now sits just right of and below the cursor at every **Scale** from 50 to 200 %, or left of it where it doesn't fit, inside the frame. A second slip, at every **Scale**: the card's place was worked out with the size of the card before, so near the frame's right edge, where it shows left of the cursor, a card that had grown or shrunk since covered the cursor or stood off from it by the difference. [94]

**Languages**
- The hover texts of the grip and of **Direction** are in German, Korean and Traditional Chinese too; the row's name and its two values are the meter's. [94]

## 29 Nov 2026 · builds 86–93

### In short

- New: the **rotation explorer**, opened with the tree button in the meter's title bar. Lay out a rotation as a tree of skills on a time line, and every skill in it shows two numbers: the DPS of repeating the rotation from its first skill up to it, and the damage of that stretch cast once. Branches side by side show which order of skills is worth more.
- It's a first version, for the Cleric only, against a training dummy, worked out with example stats from one Cleric measured in November, not yours yet: you can edit them. MP isn't counted, and other players' buffs and debuffs can't be added yet.
- In the explorer you can set your skill levels, specializations and the delays between casts, add back loops that repeat a stretch, and export and import rotations as files; four switches in **Settings → Rotation explorer**, off at first, mark where buffs and debuffs start and end.
- The explorer's **Fit** button (F) zooms and moves to show the whole tree, as far as the window allows: a tree wider than the window even at the farthest zoom shows its start, one with more branches than the window has room for shows the top ones, and the rest is a drag away.
- The meter has a grip in its bottom right corner now, shown while the overlay has focus: drag it to set how tall the meter may grow, and it shows as many players as fit. With the new **Direction** setting in **Settings → DPS meter** it grows upward instead, its bottom right corner staying in place and the grip at its top left.
- The meter's hand (**Clickable without focus**) moved from the bottom bar into the title bar, left of the eye, as on every frame. With it and the explorer's button there, a meter with two columns is a little wider: 350 px instead of 334.
- Everything new is in German, Korean and Chinese too.

### In detail

**Rotation explorer**
- New: the **rotation explorer**, a window where you lay out a rotation as a tree of skills and see what each part of it is worth on a training dummy. The tree button at the end of the meter title bar's left-hand buttons, right of the twin library's, opens it; it's gold while the explorer is open, folded too, and a second click closes it. Its title line has a gear that opens **Settings → Rotation explorer**, the hand (**Clickable without focus**), the eye that folds it to its title line (as a click on the title line does while the overlay has focus) and the ×, which closes it and keeps your trees; the gear and the hand show while the overlay has focus. It opens in the middle of the screen the first time, then where you left it; the grip in its bottom right corner sizes it, and the size is kept too. It doesn't open by itself when the overlay starts. [86]
- The window has your stats on the left, the plane in the middle, where time runs left to right from the first skill, and your skills on the right. Above the plane are the target (**Training dummy**, the only one so far), the loop length (1, 2, 3, 4, 5 or 10 min, 2 at first; one setting for all your characters), **Fit**, Export and Import, and on the right "example stats", followed by the selected path's casts, time, DPS and damage once you click a node (a skill on the plane); when that line doesn't fit beside the buttons, it moves under the plane. Under the plane, a line says what a click, a drag, the wheel and Del do. [86, 87, 93]
- The explorer is for the character the overlay knows as you, and each character keeps their own trees, levels, specializations and stats. Damage is modelled for the Cleric only so far. The class comes from the meter while the game names you, and is remembered; failing that from your own digital twin, and until then the explorer assumes a Cleric and says so. For another class it shows no skills and no numbers yet, and before the overlay knows your character, it asks you to enter a map once while it runs. [86]
- The stats on the left are what the numbers are worked out with. They start as an example, a Cleric measured on a training dummy from 14 to 20 Nov 2026, not yours until you change them, as the panel's first line and the top bar's "example stats" say. Under **You** are **Attack (as damage uses it)**, **Damage boost**, **Critical damage**, **Cooldowns**, **Discharge offered**, **Theostone procs**, **Perfect hit** and **Extra hit**, under **Training dummy** its rates: **Critical rate**, **Smite rate**, **… with Earth's Blessing**, **Perfect rate**, **Multi-hit rate** and **Condemnation crits**. A click on a value lets you type yours (Enter keeps it, Esc drops it): it turns gold, with an arrow that puts the example's back, and every node is worked out again. **Perfect hit**, **Extra hit** and the dummy's Defense line can't be changed. Each row explains itself on hover, and the panel ends with "MP isn't modelled: chains that would run out of MP count in full." [86]
- On the right are your own skills, in three groups that fold: **Active skills**, each chain skill under the skill whose level it takes (Thunder and Lightning and Discharge under Earth's Retribution, Divine Punishment under Judgment Thunder), **Stigmas** and **Passive skills**. Each row has the skill's level with − and +, or a click to type it: yours where you set it (gold), else the newer of the one your last boss fight sent (in italics, while **Use last battle's skill levels** is on) and your digital twin's, else the example's, else 1. Chain skills follow their parent's level; passives can't be placed, but their level counts. A right-click on an active skill picks its specializations, the example's at first: one counts from skill level 8, two from 12 and three from 20, each also from its own level (the first three from 8, the fourth from 12, the fifth from 16), and picks beyond that stay ticked but are struck through; **The example's specializations** goes back to the example's. A row's hover shows the skill at its level and what one cast deals to the target without buffs. [86, 87]
- This first version has limits: Cleric only; one target, the training dummy; the example's stats and specializations until you set yours, as they aren't read from your fights or your digital twin yet; no MP; your own skills only, so other players' buffs and debuffs can't be placed yet; no undo, and no copying a branch. [86, 87]

**Rotation explorer: building a tree**
- A click on a skill puts it after the selected node and selects the new one, so clicks build a chain; with nothing selected it lands in the middle of the view. A skill can also be dragged onto a node, which takes it as its last child, or onto empty plane. The first node on an empty plane is the root, framed in gold: every path starts there, and only its tree gets numbers; nodes not connected to it are faded and show "–". Dragging a node moves it with its branch, onto another node or off on its own; into its own branch it turns red and is refused. A node's right-click menu has **Delay…**, **Add a back loop…**, **Make it the root** (on the first node of a loose tree), **Detach**, **Delete (Del)** and **Delete with its branch (Shift+Del)**. Del deletes the selected node, its children moving up to its parent; deleting the root makes its first child the root, and its other branches stay where they are, loose, until you drag them onto a node. Shift+Del turns the selected node's branch red and asks, and a second Shift+Del deletes it (from the menu it goes at once). [86, 87]
- Each link shows the delay after the previous cast in milliseconds, such as +402, just above its node's row; it's orange where the node's timing warns. A new node gets a measured gap: the median for that pair of skills where it was seen 3 times or more (its hover says how often), else the usual gap after the skill before it (plus 1.4 s for a Bolt's charge). Click the delay, double-click the node, press Enter or use **Delay…** to type another (0 to 60,000 ms); ← and → change it by 10 ms, with Shift by 100 ms. A selected node's path from the root turns red, and a dashed arc runs from it back to the root with the delay back, such as ↺ +650 ms, which a click lets you type too. [86, 87]
- **Add a back loop…** repeats a stretch. Its card picks where to go back to (**itself** at first, or an earlier node on its path), **Times back** (1 to 99) and **Delay back (ms)** (the measured one until you type one), and **Keep** or Enter sets it. The path then goes back that many times before the node's children come, so the stretch runs once more than that, and a loop inside it runs in full each time. It shows as a dashed blue line under the nodes with a label such as "×2 · +875 ms", which a click opens again, and the node's menu gets **Back loop…** and **Remove back loop**. A back loop is removed when a move, a detach or a delete takes the node it goes back to off its path. Back loops under the same row each run at a depth of their own, the outer ones lower; arrowheads into one node sit side by side, a line has a gap where another crosses it, and a line steps around nodes in its way. A path that runs to more than 4,096 casts with its back loops is cut there, and the node says so. [87–90]

**Rotation explorer: the numbers**
- Every node of the root's tree shows two numbers. In bold, its loop's DPS: the path from the root to it and back to the root (one pass), repeated for the loop length, its damage divided by that time. Under it, the damage of the path from the root to it cast once, each cast in full with its later damage over time, summon strikes and the procs it sets off. A skill that can't be cast when its turn comes is left out of that pass: on cooldown, a chain skill that wasn't offered, or a condition not met, such as Condemnation without Chain of Torment on the target. It deals nothing, and the delay after it isn't spent, so the next cast comes sooner; in a later pass it's back once it can be cast. The numbers are worked out in the background a moment after each change, the selected path first ("…" until they come), so the window doesn't stall. [86]
- Every hit counts its average over Criticals, Smites, Perfect hits and extra hits at the target's rates. Two chances change what gets cast, so they're drawn instead: Discharge being offered after Thunder and Lightning (57 % with the example's stats) and Condemnation's reset on a Critical. A node whose path depends on them is worked out over 8 to 128 such draws, until its DPS is known to 0.2 %, and branches side by side get the same draws, so they compare fairly. A node that relies on a draw shows a small dice icon. [86]
- A node's hover shows the skill at its level with its specializations, what this cast deals (and its range with luck), when it's cast after the root, the damage from the root to it, and its loop: the DPS, with how far one real run may land (±). Warnings are orange: Judgment Thunder sooner than the 1.4 s it was measured to repeat in, a chain skill long after its parent, something not modelled, back loops cut, a specialization that isn't in the model. Problems are red: what was left out in the loop, and "Left out here: …; no damage, no time" for a node left out when its path is cast once, whose icon is then faded; a node never cast in its loop gets a red border. On its icon a node shows "!" for the first two warnings, about its timing, and "?" when something on its path isn't modelled or measured; back loops cut show only in the hover. [86, 87]
- While a node is selected, each node on its path gets a badge with how often it was left out of the times its turn came in the loop, such as 20/21 (none where it would read 0); with **Settings → Rotation explorer → Left-out casts as a percentage** it shows the share instead, such as 95.2%. A node whose badge doesn't fit grows, its box and icon but not its text, and the delay after it keeps clear of it. [86, 88, 93]
- What the Cleric model counts: the chains (Thunder and Lightning only right after Earth's Retribution, with only Judgment Thunder, Divine Punishment, Prayer of Amplification or Divine Aura between; Discharge after it at the offered chance; Divine Punishment 0.55–1.45 s after Judgment Thunder; Condemnation only while Chain of Torment is on the target), the damage over time of Chain of Torment, Debilitating Mark and Earth Punishment, Divine Aura's strikes, the effects of Prayer of Amplification, Earth Punishment and its Earth's Blessing, Light of Protection, Chain of Torment, Debilitating Mark and Noble Aura, and the procs of Empyrean Lord's Grace, Noble Aura and the Theostone. Heals and other skills without damage take their delay and cooldown. Not counted: MP, misses, your position (front or back), movement and boss mechanics. Voice of Doom, Power Burst, Assault Mark and Root were never measured, so their damage comes from their tooltips, and every node whose path casts them shows "?"; a specialization that isn't in the model counts as not picked, with a "?" and a line saying so in the hover. Lightning Strike Scattershot is never cast, as it needs a stagger and the dummy never staggers. The skills' numbers per level are those of the 4 Nov 2026 patch. [86, 87]

**Rotation explorer: the view and its marks**
- The mouse wheel zooms time around the pointer, 1.25 times a notch, from 2 to 600 px per second, the width of a second on the screen (200 at first); rows never move up or down. Dragging empty plane, or dragging with the middle button anywhere, moves the view. A ruler along the top counts the seconds from the root, with faint lines a second apart; both show only while every node of the root's tree stands within half a second of its time: nodes keep their size, so zoomed far out they push each other apart and the ruler would show wrong times. The one-second lines also hide while a second is narrower than 6 px, where they would only grey the plane; the ruler stays, labelled in larger steps. The keys (F, Home, Del, Enter, ← →, Esc) work once you've clicked the plane; Esc gives up a drag (a node being moved stays where it was), else hides the arrow a pressed mark draws, else clears the selection, as a click on empty plane does. [86, 88, 93]
- **Fit** (the button, or F or Home on the plane) zooms time so that the root's tree and 2 s more fill the window's width, or further out until everything drawn fits in that width, loose nodes, marks, back loops and their labels included, and moves it to the window's top left; the button then reads **Unfit**, which, like F or Home, puts the view before it back. While fitted, the view fits again when the tree grows past the window's sides (an edit, marks switched on, numbers coming in), but not while you drag, resize the window or just click; a wheel zoom or a drag of the view ends the fit. As nodes keep their size, a long tree can be wider than the window even at the farthest zoom, 2 px per second: the Fit then shows the tree's start, and the rest is a drag away, as its hover says ("as far as the window's width allows"). The zoom only stretches time, so a tree with more branches than the window has room for shows its top ones, the rest a drag away too. A tree that comes in, when the explorer opens, after an import or for another character, is fitted at once, and its **Unfit** goes to the opening zoom. [86, 87, 93]
- Four switches in **Settings → Rotation explorer**, all off at first, mark on the root's tree where buffs and debuffs start and end: **Buff starting nodes** and **Buff ending nodes** for buffs on you (dashed blue), **Debuff starting nodes** and **Debuff ending nodes** for debuffs on the target (dashed red). A start mark, with the icon of the skill that caused it and a small play sign, stands right behind the node whose cast puts it up, on every path from there; an end mark, the icon crossed out, stands where it runs out on each path, and one still on after a path's last node stands right after it with the time left, such as "+288 s". From the Cleric's own skills that's, for example, Earth's Blessing and Prayer of Amplification on you, Chain of Torment and Debilitating Mark on the target; Light of Protection, on until it's removed, gets a start mark only. A mark's hover says what starts, ends or lasts, how long after which cast, and whether it renews one still on. A press on a mark draws an arrow to the node that caused it, and its right-click menu has **Jump to source**. Marks push later nodes to the right, never up or down. [88, 90]

**Rotation explorer: files, settings and scenes**
- **Export rotation** (the download icon) asks "Store your stats in the file too?" (**With my stats**, **Without**, **Cancel**), then saves the tree with its back loops, the level of every skill, the specializations, the loop length and the target as a JSON file, named like rotation-cleric-2026-11-29.json. **Import rotation** (the folder icon) reads one: a file with stats asks whether to **Use the file's stats** or **Keep mine**, and one without asks before it replaces a tree that's on the plane. It replaces the tree, the levels, the specializations and the loop length, which is one setting for all your characters; **Keep mine** keeps only your stats. A file the explorer can't read, one with more than 500 nodes or one for another class is refused with a note. Both buttons show only while your class is modelled. [87]
- Each character's trees, the levels and specializations you set and your stat changes are kept in explorer.json in the rotation-explorer folder next to the settings, saved a second after each change and when the window closes. The first save of each session keeps the file before it as explorer.json.bak, and a file the explorer can't read is set aside as explorer.json.unreadable, the explorer then starting empty. Zoom, position and the selection aren't kept: each tree that comes in is fitted. [86, 87]
- **Settings** has a new **Rotation explorer** tab, between **Digital twin library** and **System**, which the explorer's gear opens: **Left-out casts as a percentage** and the four mark switches (all off at first), **Clickable without focus**, **Title line always clickable**, and the explorer's **Scale** (50–200 %) and **Opacity** (20–100 %), both 100 % at first. **Settings → Visuals** has a **Rotation explorer** section with the last four, and **Settings → General** lists it under **Clickable without focus**. The explorer takes clicks while the game has focus at first, also with settings from before, until you turn that off; **Title line always clickable** is off at first. [86, 88]
- **Settings → Scenes** lists the explorer like the other frames, so a scene, its shortcut or a workflow opens, folds or closes it and puts it in place, and **Minimize all frames** folds it with the others. Scenes saved before this version have it closed: applying one, by hand, by its shortcut or by a workflow, closes an open explorer. Set its row to **Open** or **Folded**, or **Overwrite** the scene, to keep it. [86]

**DPS meter**
- New: a grip at the right end of the meter's bottom bar, where the hand was. Drag it up or down to set how tall the meter may grow: while you drag, the meter is that tall, and once you let go it's the most it grows to. The table, the current boss pull and every earlier pull you open under **Boss fights** then each show as many players as fit, all the same number and at least one, and scroll the rest with the mouse wheel; with fewer players the meter is only as tall as they need. It sets the height only; the columns still set the width. A double-click on the grip makes the height automatic again. The grip shows while the overlay has focus and the meter isn't folded, and a press that only gives the overlay focus does nothing. The height goes from the title bar, the column headings, one row and the bottom bar up to the screen's height above the taskbar, and it's kept for the next start. [91]
- While the grip sets the height, **Settings → DPS meter → Visible rows** is greyed out and reads **Grip**, with a note under it; a double-click on the grip brings it back. [91]
- New: **Direction** in **Settings → DPS meter**, under **Visible rows**: **Grows downward** (at first), as before, or **Grows upward**, for a meter in a screen's bottom right corner. Growing upward, the meter's bottom right corner stays put as it grows and shrinks (players coming and going, boss fights, folding, columns, the UI scale, the grip) and when it comes back from the taskbar, and the grip sits at the top left of its title bar, left of the reset button. It never grows taller than the room between its bottom edge and the top of the screen, so its title bar stays on the screen; with automatic height it then shows fewer rows than **Visible rows**. Switching the direction leaves the meter where it is, and the rows keep their order either way. Scenes now keep the meter's corner by its direction, so a scene saved while it grew the other way puts it in the same spot; scenes saved before place it by its top left corner, as they did. [91]
- The meter's hand (**Clickable without focus**) moved from the bottom bar's right end into the title bar, between the minimize button and the eye, where every frame has its hand. It still shows only while the overlay has focus, and a click still switches it. The tour's **Clickable without focus** step points at it there. [91]
- The meter is never narrower than its title bar needs, its buttons and 40 px for the map's name, now that the explorer's button and the hand are there: with the two columns shown at first it's 350 px wide at 100 % UI scale (334 before), and 376 px while the tour's "?" is still in the title bar. A meter whose columns make it wider keeps its width. On a two-column meter the map's name, where you drag the meter, gets less room than before (60 px, or 40 px growing upward), and the ping and FPS graphs below, as wide as the meter at 100 %, grow with it. [91]

**Languages**
- The rotation explorer's texts are in German, Korean and Traditional Chinese, and so are the meter's new ones and the tour's new text about the hand; the Chinese interface keeps the game's English names there too, such as Earth's Blessing. After a switch of the language, the explorer's target name, its loop lengths and the hint under its plane follow only when the explorer is opened again. [91, 92]

## 27 Nov 2026 · build 85

### In short

- Hovering over the odyle energy now shows how many rewards it pays for (40 odyle each at first), how many runs that makes with premium (2 rewards per run, so 120 odyle is 1.5 runs), and the time to the next +15.
- The bottom bar can show the rewards or the runs with premium instead of the odyle energy, and the price of a reward can be changed: both in the new **Odyle energy** section in **Settings → DPS meter**.

### In detail

**Odyle energy**
- Hovering over the odyle energy in the bottom bar shows all of it, whatever the bar shows: the energy as the game shows it (for example 120(+160)/840), the rewards it pays for at the set price (7 rewards at 40 odyle each; the odyle and what's in brackets count together), the runs with premium, which gives 2 rewards per run (3.5 runs; "run" up to 1, "runs" above), and the time to the next +15 (for example 1h 30m, in its last minute in seconds). The game sends no time for the +15: it comes every 3 hours from 01:00 UTC (02:00 in Germany in winter), as a recording showed, and the overlay counts down to that. [85]
- New section **Odyle energy** in **Settings → DPS meter**: **In the bottom bar** picks what the bar shows beside the FPS: **Odyle energy** as the game shows it (at first), **Rewards** or **Runs with premium**. **Odyle per reward** sets the price of one reward, from 5 to 200, 40 at first. [85]

## 27 Nov 2026 · build 84

### In short

- The meter's bars now fill the whole row: each player is a rounded card, and their colour fills it from the left as far as their value in the column you sort by goes against the top player's. A boss fight's rows look the same, a little smaller.
- The bars are coloured by class now: every cleric has the same colour, every gladiator another. **Bar colours** in the settings switches back to a colour per player.
- New: the game's frames per second beside the ping, counted the way the Xbox Game Bar counts them. A click shows the last ten minutes as a graph with the 1 % low (the slowest frames of the 2 seconds before), on its own or beside the ping graph. **Settings → DPS meter** sets how often they're measured (every 0.1 to 2 seconds).
- New: your odyle energy beside the FPS, as the game shows it, e.g. 120(+160)/840.
- The ping and FPS graphs now draw smooth lines and have their own size and opacity, all set in their new sections in **Settings → DPS meter**; at first, both side by side are as wide as the meter. Their hint shows only while the overlay has focus.
- The fight graphs show their option boxes only while the overlay has focus, and the curves' legend only while a graph is open.
- Overhealing is hidden at first now, for new settings: healing and HPS count only the HP a heal restored.

### In detail

**DPS meter**
- New look for the bars: each row is a rounded card on a dark track, and the bar is its background, in the player's colour, fading in from the left to full strength at its end. It reaches as far as the row's value in the sorted column goes against the top row's, so the top row fills its card; before, the bar was a thin slanted line along the row's bottom. The players' colours are darker now and all equally bright, so every value stays readable on them (white and the columns' own colours at 4.6:1 or more where a bar is at full strength), and the track keeps text readable over a bright game behind the meter. Cards stand 3 px apart (a boss fight's 2 px), so the meter grows by 2 px per row; the selected row's glow shows over the bar, and the row under the cursor lightens. [84]
- **Bar colours**, with the meter's look in **Settings → Visuals** and **Settings → DPS meter**: **By class** (at first) gives every player of a class that class's colour, so all clerics look alike and gladiators have another; **By player** is the colour per player as before, handed out in the order they appear, new each fight. The class colours take another meter's for the Cleric (teal), Sorcerer (steel blue), Elementalist (indigo) and Gladiator (plum) and put the other classes evenly between them, just as soft: Ranger green, Assassin olive, Templar gold, Chanter orange, Brawler red. All are as bright as the bars' other colours, so every value stays readable, and the class icon beside the name tells them apart too. [84]
- **Settings → General → Overhealing** is hidden at first now: healing and HPS (in the meter, the player details and the fight graphs) count only the HP a heal actually restored. Settings from before keep their choice; switch it to **Hide** there for the new way. [84]

**Game FPS**
- The meter's bottom bar now shows the game's frames per second beside the ping while the game runs. Windows reports every frame a program hands over to be shown (DXGI's Present), and the Xbox Game Bar and PresentMon count these reports; the overlay counts the game's own and reads or changes nothing in the game. A click on the figure opens the last ten minutes' frame rate below the meter, two minutes at a time: on its own at the meter's left edge, or to the right of the ping graph while that's open. Each graph closes with a click on its icon, both with the meter's folding. The mouse wheel or a drag moves through them, and the pointer reads off a moment. Dashed like the ping's 99 %, the **1 % (2 s)** line is each value's 1 % low: the rate that 99 % of the frames in the 2 seconds before it reached, one over the frame time that 99 % of them took no longer than. A frame still on screen counts with its time so far, so a freeze pulls the line down at once. [84]
- How often a new value comes: **FPS measured every** in **Settings → DPS meter → Game FPS**, from 100 ms to 2 s, 250 ms at first. Each value covers the time since the last one and goes by the frames' own time stamps, so a short one is as exact as a long one; values show about a quarter of a second late, as Windows hands the reports over in batches. Checked in the game: a steady 92–97 fps at both 100 ms and 250 ms. [84]
- **Settings → DPS meter** has a **Ping** section and a **Game FPS** section now, each with **Smooth curve**, on at first. It draws the graph's two lines (the ping with its 99 %, the FPS with its 1 % low) as an average of the values around each, as the fight graphs' **Smooth curves** do: about 5 values on either side, and never across a gap. Single jumps no longer make the lines jagged, dips and peaks stay where they were, and hovering still shows each value's own. [84]
- The ping and FPS graphs have their own **Scale** and **Opacity**, in **Settings → DPS meter → Ping and FPS graphs** and in **Settings → Visuals**. At **Scale** 100 % (at first) both side by side are as wide as the meter above them, and they grow and shrink with its columns; one alone is half that. Before, each was 320 px wide at the UI scale. **Opacity** works like the meter's (60 % at first: a see-through panel with lines and text at full strength); before, the graphs went by the meter's. [84]
- The hint under each graph ("Scroll or drag to move through…") shows only while the overlay has focus. [84]
- The graphs' scale and clock times are in the meter's own text colour with its dark halo now, and the lines have the halo too, so they stay readable over a bright game behind them. [84]

**Odyle energy**
- The meter's bottom bar shows your odyle energy to the right of the FPS, as the game does: its icon, what you have, in blue brackets what recharge items added, and the most there can be (for example 120(+160)/840). The game sends it when you log in and whenever it changes (a recharge item, the regular refill), so it shows from the first of those after the overlay started, while the game runs. The game doesn't send the maximum; 840 is the one it shows. [84]

**Fight graphs**
- While the game has focus, the frame no longer shows its option boxes, ticked or not: **In thousands (K)**, **Each party member**, **Other members' deaths**, **Smooth curves** and **Equal time scale** come back with the overlay's focus, as only then can they be clicked. Before, the ticked ones stayed. [84]
- The curves' legend (**You** and the others) and the members' options (**Each party member**, **Other members' deaths**) show only while at least one metric's graph is open, in the Fight tab and the Comparison tab. With every graph folded they no longer stand alone under the overview. **Smooth curves** stays with the overview, which it smooths too. [84]

## 26 Nov 2026 · build 83

### In short

- Your frames now stay where you put them after **Update now**, and after Windows shuts down or restarts with the overlay open. They used to come back in the top left corner, and a skill monitor at a size above 100 % came back wider. Updating to this version with **Update now** still moves them one last time; after that they stay.
- The meter, closed while minimized to the taskbar, no longer opens off the screen the next time.
- The fight graphs' overview can now show DPS, HPS, damage taken and UHS in thousands on one scale, so you can compare their heights: **Overview in thousands (K)** in **Settings → Fight graphs**, or the **In thousands (K)** box beside **Hide overview** above the overview. Aggro, stagger and recovery time keep their 0–100 % scale, now on the right.
- The fight graphs' overview can now also mark the other party members' deaths, not only yours: **Other members' deaths in the overview** in **Settings → Fight graphs**. Their crosses are grey-blue; yours stay white.
- Hovering over a death's cross in the fight graphs now always names who died there.

### In detail

**Fight graphs**
- New: **Overview in thousands (K)** in **Settings → Fight graphs**, also as **In thousands (K)** beside **Hide overview** above the overview. Off (the default), every curve of the overview goes up to its own peak (100 %), as before. On, DPS, HPS, damage taken and UHS (also the group's, with *) share one scale on the left, labelled like the metric graphs below (50K, 1.2M), so their heights compare; aggro, stagger and recovery time (a share, gauge points and seconds) keep going up to their own peak, read on a 0–100 % scale on the right. With none of those four shown, the overview stays as with the setting off. Hovering shows each value as before. [83]
- New: **Other members' deaths in the overview** in **Settings → Fight graphs**, hidden at first. Shown, the overview marks the other members' deaths too, as grey-blue crosses that stand apart from your white ones, even with colour blindness; your crosses are drawn on top. Hovering over one says who died. **Other members' deaths** stays the setting for the graphs below and the Comparison tab, so either can be on without the other; its box in the frame now says so when you hover over it. [83]
- Fixed: hovering over a death's cross often showed the card of the second before it, which left that death out or named only someone who died just before. The card now names everyone whose cross the cursor is on, in every graph and in the Comparison tab. [83]

**Frames**
- Fixed: after **Update now**, the group frame, skill monitor, fight graphs and Hidden Cubes frame came back in the top left corner, a bug as old as that button. Its shutdown, which a Windows shutdown, restart or logoff with the overlay open goes through too (closing the overlay with the meter's cross doesn't), closed each frame once more after the meter had closed it, and on that second close the frame saved the 0,0 a closed window reports as its place; the skill monitor also saved its width as if at 100 %, so at a size of 150 % it came back half as wide again. Now a frame saves nothing once it's closed. The update to this version still runs the old version's shutdown, so with **Update now** the frames move one last time: drag them back or apply a scene. With **Update automatically** on, closing the overlay with the meter's cross installs the update instead, and nothing moves. [83]
- Fixed: the meter, minimized to the taskbar with its − button and then closed (from the taskbar, for example, or by Windows shutting down), saved the place Windows gives minimized windows, far off every screen, and opened there the next time. It now keeps the place where it last showed, and a place off every screen that an older version saved (or a screen that's gone since) no longer counts at the start: the meter then opens where Windows puts it. Folding it with its eye never moved it. [83]

## 25 Nov 2026 · build 82

### In short

- In the new version of Ludra's raid from the 18 Nov update, the overlay now shows the bosses' names, as long as it is running when they appear: the Central Abyss Fusion Reactor (the cube at the start), Abyssal Wings Ketu or Isolation Specialist Rahu, and Eternal Ludra. The raid also gets a history entry of its own, Abyssal Forge: Ludra, instead of staying in the one of the map you came from.
- When your group wipes at Eternal Ludra, the pull now ends there as a failed attempt, and the next pull counts as his next attempt instead of a new boss.

### In detail

**Game data**
- The game data is now the Steam client's of 18 Nov 2026 (upstream Aion2Flow's Steam data, client build 26728906), where it was that of 12 Nov. It adds the version of Ludra's raid that came with that update: its map, Abyssal Forge: Ludra, and its 19 NPCs, among them the bosses Isolation Specialist Rahu, Abyssal Wings Ketu, the Central Abyss Fusion Reactor and Eternal Ludra. Until now these bosses had no names, and as the overlay didn't know the map, the whole raid stayed in the history entry of the map you came from (Altgard in the histories of 22 Nov), and a workflow set to start when **you enter a dungeon** didn't start there; now it does. Ketu's and Eternal Ludra's pulls now start with the first hit on them: the overlay took them for bosses only at the HP update that first hit brought, so their pulls began with the next hit, up to 0.6 seconds later, and a pull missed up to 136,170 damage. A boss's name comes only with the message that brings it into sight (its spawn), so the overlay has to be running when it appears: the recording of 24 Nov began during the cube's fight, so there the cube stays without a name. A few names changed too: in English 16 NPCs (Grudge Bearing became Grudge-Bearing, Snowfield Lagur Tundra Lagur) and 20 skills (the monster skill Smite Ground is Ground Smash now, and two Brawler skills got new names), in German those two Brawler skills and two holiday treats. In the 116 other recordings and histories no number moves. [82]

**Boss fights**
- Fixed: Eternal Ludra doesn't heal back to full when the group wipes. In the new version of his raid he is taken away when the group dies and sent anew 2 to 3 seconds after the last death, as a new monster, which the overlay took for another boss: the pull stayed on as if he were still fought until five minutes after its last hit, and the next pull got a boss number of its own with attempt 1. Now a monster arriving with the code of a boss whose pull is on ends that pull as a failed attempt at its last hit, and the newcomer's pulls are that boss's next attempts. A boss fought within the last 1.5 seconds isn't ended this way, as the game also sends a boss's code when a twin of it comes into sight. It takes the boss's code: a boss sent anew that the game data doesn't know yet still counts as a new boss each time, and the first wipe after the overlay missed his spawn (started late) isn't caught. In a recording of 24 Nov, Eternal Ludra's 9 pulls were 9 bosses with one attempt each; now they're his failed attempts 1 to 8 and the kill on attempt 9, and each wipe shows as a failed attempt 2 to 3 seconds after the last death. The deaths beside the names now start over with each of his pulls; before, they ran on into the next pull after the 5 of the 8 wipes that came less than a minute before it. With **Boss battles only** each pull stays a history entry of its own, as before. A failed attempt's aggro now counts only until he is sent anew; before, the pulls that came within five minutes after the wipe counted in it too, so in that recording a player's aggro in a failed attempt moves by up to 24 points. Apart from that, what each pull counts stays the same, and in the 116 other recordings and histories, as in history entries saved before, nothing changes. [82]

## 23 Nov 2026 · build 81

### In short

- Each scene in **Settings → Scenes** has a new button with four arrows next to **Overwrite**: it saves only where your frames are now into the scene, and keeps everything else, such as which frames are open, the shortcut and the scene's place in the list.
- **Settings → System** now says who made what, with links to both GitHub pages: Aion2Flow by cloris-chan, the foundation, and Aion2Heal, this healer version.
- The fight graphs' overview can show **Taken***, the whole group's damage taken per second. A cleric now sees it there in place of their own.
- Three new switches in **Settings → Fight graphs** choose, for UHS, damage taken and recovery time, between the whole group's value (marked *) and your own. **Auto**, the default, gives a cleric the group's and everyone else their own. UHS and recovery time also decide what your best runs are ranked by; damage taken never does, your best runs always go by your own.
- Two new skill monitor settings, both off at first: **Debuffs from anyone** shows everyone's debuffs on your target, not only yours, and **Buffs from anyone** everyone's buffs there. What's on you shows as before.
- When the game hands one creature's id to another, such as a dead spirit's to another player's summon, the overlay now keeps the two apart in new fights, so damage and healing count for whoever owned the creature at the time; and a player's spirit whose owner the overlay never saw no longer counts as a monster.
- In PvP the group frame now shows enemy players' debuffs on your group as debuffs, with the violet frame, also in battlefields, where enemies carry your faction: a player who fought you or your group counts as an enemy, for the skill monitor's new settings too.

### In detail

**Scenes**
- New: a positions button with four arrows beside each scene's **Overwrite** in **Settings → Scenes**. The first click asks (**Positions?**), the next saves only the frames' positions into the scene: where each open or folded frame is now, and for a closed one where it will open next (its last place, or one a scene applied since gave it). Everything else stays as the scene had it: which frames are open, folded or closed, where they take clicks, the scene's name, its place in the list, its shortcut and the workflows that use it. A frame whose corner (the top left one; the group frame's top right one while its auras are on the left) is off every screen now keeps its position from the scene, even if part of the frame still shows, and so does the twin library while it's closed. As with **Overwrite**, a double-click only asks, and during the tutorial it does nothing. **Overwrite** still saves the whole scene as the frames are now. [81]

**Settings**
- New: **Credits** in **Settings → System**, above the patch notes. Aion2Flow by cloris-chan is the foundation: the packet capture and combat parsing, the game data (names, icons and the boss list), the DPS meter (without its title bar navigation) with its boss bar, **Boss** column and **Boss battles only**, the player details, the history of recent fights with its playback, the skill monitor, the global shortcuts, the automatic updates, the language setting and Aion2Flow's own texts in English, Korean, Chinese and German. Aion2Heal, this healer version, adds everything else, including the group frame, the digital twin library, the meter's HPS, healing (with or without overhealing), UHS, recovery time, damage taken, aggro, stagger and kill columns, the fight graphs and best runs, the boss fights per pull, scenes and workflows, the Hidden Cubes, the boss alert, the tutorial and the meter's title bar navigation. Each comes with a link to its GitHub page, which opens in your browser through Windows Explorer, so the browser normally doesn't run as administrator like the overlay. [81]
- Two small slips in the translations are fixed: the Korean tutorial's step about the title bar buttons said 보관함를 (now 보관함을), and the Traditional Chinese hover text of a frame's close button called the meter DPS 計量表, where everything else says DPS 統計表. [81]

**Fight graphs**
- New: **Taken*** in the overview, the whole group's damage taken per second: the Taken graph's **Party** line, in Taken's colour. Its legend entry's hover note says it's the group's, and that your best runs still go by your own damage taken. [81]
- New: three switches in **Settings → Fight graphs**, right under **Overview**: **Group or own UHS**, **Group or own damage taken** and **Group or own recovery time**. A click goes through **Auto**, the group's value (UHS*, Taken*, Rec.*) and your own (UHS, Taken, Rec.); a row is ticked while it gives the group's value for your class. **Auto** gives a cleric the group's values and every other class their own, as UHS and Rec. had it, so on Auto a cleric's overview changes only in showing Taken* in place of their own damage taken. [81]
- The UHS and recovery time switches also decide what your best runs are ranked by: new bests and their banner, the bests in the title line, the dotted best line, and the runs tables' values, best marks, sorting and the * in their column heads. The damage taken switch never does: your best runs always go by your own damage taken, as how much the group takes isn't up to you, and while the damage taken switch gives your class Taken*, a note under the **Best runs** table says so. A UHS* or Rec.* set to the group's by hand says in its hover note that the setting made it so, not your class. [81]
- Trying a switch costs no best: while a switch says otherwise, the runs that are bests by Auto's values stay kept, and a new run that beats one of them is kept too, without a banner, so they're all there when you go back to Auto. Runs kept only as bests by a switch's values leave the runs tables when you switch back, and go for good the next time a run of that boss is kept while the switches give Auto's values. [81]

**Skill monitor**
- New: two settings in **Settings → Skill monitor**, right under its on/off switch, both off at first: **Buffs from anyone** and **Debuffs from anyone**. Off, the monitor shows what it did: the buffs on you whoever cast them, and on your target only yours, as debuffs. The settings change only what shows on your target: what's on you and the cooldowns stay as they were. [81]
- **Debuffs from anyone**: the debuffs ticked under **Debuffs on target** show on your target whoever cast them. **Buffs from anyone**: the ticked buffs on your target show whoever cast them, and your own buffs there count as buffs (gold), where they showed as debuffs (violet). Each skill keeps one buff and one debuff timer: a buff on you keeps the buff timer, one on your target shows there only when there's none on you, and of several, the one with the most time left shows. [81]
- Your target is whom your last aimed skill went at, as the overlay can't see the one you picked. Heals don't change it, so for a healer it's practically never a party member, and outside PvP **Buffs from anyone** seldom adds anything; in PvP, with an enemy player as your target, it shows their own buffs and their side's. Buffs on you already showed whoever cast them. [81]
- On your target, with these settings, the game data says which auras are buffs and which are debuffs: it labels many class skills' own effects as one or the other. Where it labels a skill both or neither, the caster's side decides: an aura cast from the other side is a debuff. On a friendly player that's an enemy player's; on an enemy player everyone's but its own and its side's; on an NPC every player's, the other faction's too, as at an Abyss boss both factions fight. Sides go by faction, with two exceptions: your party and force always count as yours, and a player who fought you or your party or force on this map counts as the other side whatever their faction, as in battlefields, where the other side carries your faction too. A fight is a hit the game data calls damage between that player themselves (not their summon) and you or one of your party or force, either way, once the overlay knows both as players; a new map starts over, a meter reset doesn't. Any other player of no known faction counts as yours, and so does everyone else while the overlay doesn't know your faction. A summon is on its owner's side, whether it cast the aura or is your target. In 35 of the 37 recordings where the game data labels class skill auras on your target one or the other, both agree on every such aura (the skill monitor shows class skills only); in the other two, both PvP, the game data is right on a few buffs whose caster the overlay had on the wrong side. In two battlefield recordings this makes 83 auras your party or force put on enemies of your faction debuffs, which the faction alone would have taken for buffs. [81]

**DPS meter**
- Fixed: the game gives a creature's id to a new one later on the same map: a dead spirit's id to another player's spirit or summoned object, a monster's to a player's summon, a summon's to an object. The overlay told the two apart only when the game data knew both codes, and never by their owners, so it took the newcomer for the earlier creature: all the hits on that id went to its last owner, and a monster whose id a summon took counted as that summon, with no boss bar and the hits on it lost. Now every spawn that carries a code is checked against the id's last one: another code (also one the game data doesn't know) or another owner makes it a new creature that takes nothing over, so a summon's hits, heals and shields count for the player who owned it when it dealt them. A monster or boss whose spawn the overlay saw with its code keeps its bar and the hits on it when a summon later takes its id; one whose spawn it missed (started too late) or saw without a code is still taken for the summon. In 68 recordings numbers move in 3. In a Draupnir run a Wind Spirit's 8,839 damage and 682 healing now count for its owner, not for the player whose creature got its id later, in the Transcendent Bakarma fight too; in another dungeon run 13,644 damage does. In the PvP boss recording about 0.8 million damage moves between players' rows (Sorcerers +582,771, Elementalists −545,722, Clerics −96,019), 9,890 of it to a creature whose spawn named no owner, on a row of its own that the meter doesn't show. Eternal Ludra coming back under the id of a player's Fire Spirit (build 80) should now get a bar, without a name, like his comeback before it: that spawn carried a code the game data lacks, which the history doesn't keep, so this is shown with made-up packets only. History entries saved before keep what they had, also in playback. [81]
- Fixed: a player's spirit, trap or Divine Aura whose spawn named no owner counted as a monster: hits on it counted as damage, and finishing it as a kill and a last hit. Now its game-data code decides: the players' Fire, Water, Wind, Earth and Ancient Spirits, Ensnaring and Explosion Traps and Divine Auras, known by their codes, are players' summons also without an owner (NPCs of those names stay NPCs). In 68 recordings 349 such creatures appeared and 33 of them took damage that counted. In the meter one player in an Abyss recording loses 2,121 damage, and in that and the PvP boss recording 62 last hits go; the rest of that damage, and 1 kill, was on rows the meter doesn't show. In boss fights the PvP boss recording's two fights lose 16 and 6 last hits (the fix above gives one of the 6 back), and the Abyss recording's Executor Tamasa fight 1 kill and 20 last hits. [81]

**Group frame**
- Fixed: in PvP, an enemy player's debuff on someone in your group showed as another player's buff (under **Buffs cast by others**, hidden at first), or not at all when the overlay didn't know the caster as a player. Now an aura the game data labels a debuff is one, whoever put it there: an enemy's Chain of Torment, Heal Block or Fire Mark, or the Theostone proc Khrudgelmir's Silence. One it labels both or neither, such as Poach, Grapple or Divine Punishment, is a debuff when it comes from a player who fought you or your party or force on this map (a fight as under **Skill monitor**), whatever their faction, or from that player's summon; before that player's first fight with you or them it still shows as another player's buff. The faction couldn't tell: none of the 101 players who fought a group in the recordings and saved histories read as the other faction. 32 carried your faction, all from other servers (in battlefields both sides carry yours), and 69 came while the overlay didn't know yours yet. Of 629 enemy players' auras on a group there, 622 now show as debuffs with the violet frame, where none did: 247 by the game data's label and 375 because the caster had fought the group. In PvE nothing changes. [81]
- Fixed: a buff or debuff from a creature on an id the game had given another creature before counted as the earlier creature's, and so its owner's: in the PvP boss recording 9 of a member's own spirit's auras on the member showed as another player's. Now an aura comes from the creature that has the id when it's put on. [81]

## 23 Nov 2026 · build 80

### In short

- At Ludra's last boss, Eternal Ludra now has a boss bar with his name and a boss fight, and the meter counts your damage on him: it left all of it out. After a wipe the game sends him back under a code its data doesn't know, so that bar has no name; and if he comes back under an id a player's summon had before, the overlay still misses him.
- Damage on adds the game data files as summons, such as the Sniping Crokas in Krao Cave, now counts too: up to 2.8 % of a run's damage was missing.
- If the overlay starts while you're already playing, it no longer forgets who you are as soon as the game names you (in the party list, or in your own kill message in the Abyss): the group frame, the skill monitor and training dummy pulls keep working, and the overlay now remembers your character for the next start.
- In PvP, the game's message that one player killed another no longer puts the killer's name on someone else's row, and a row with damage no one dealt, which that let in, is gone.
- At the sword boss event, the boss bar no longer shows an extra nameless boss at 0 % for about half a minute, and the map's history no longer lists it.
- Behind the scenes, nearly two thirds of all hits are now looked up in the game data by their real effect; that changes no numbers.

### In detail

**Players**
- Fixed: an overlay started after the game said which character you play (it says so only at login and on a map change) knows you by your id alone at first. Unless it remembered the character you play, the first packet naming you with your server took "you" away again, and nothing gave it back until the next map: the group frame had no row, buffs or position of yours, the skill monitor, training dummy pulls, best runs and the Hidden Cubes finder didn't know you, and the meter lost its "you" marker, with the Self, Party or Force scope your own row too. In 9 of 68 recordings this happened 14 times: 13 times through the party list and once through your own kill message (a minute of Abyss farming, 18 s in). Now a packet naming the id the game pointed you out by names you: you stay "you", and that name and server become the character the overlay remembers, also over another one it remembered before. A packet with only a server other than the remembered character's no longer gets mixed with that character's name, and once the game's own-character packet has named you, its name stays. The id you had on the map before, carried over when the next map's id came only after the change, is still dropped as soon as the game names someone else under it. In the 68 recordings "you" is no longer lost: the Abyss farm keeps you to the end, with your 6 kills, 4 last hits and 20 credited in the row marked "you". This changes no number in the meter or in a boss fight. [80]
- Fixed: in PvP, the game's message that a player killed another player gave the killer's name and server to the wrong player. The message starts with who died, and a player's id takes only 1 or 2 bytes there where an enemy's takes 3, so the overlay read the killer a byte or two too late: as an id from 1 to 127 (the killer's divided by 128) or from their server's bytes (1150 or 1151), and 11 such messages didn't read at all. In 68 recordings there were 1,709 of them, all but one in two PvP recordings. In those two, 227 ids carried two or more names over a map: at its end 19 rows in the meter showed a killer's name, and 26 killers seen only through their kills had no name. Now the overlay reads the killer where the message has them, and every id carries one name. Two numbers change with it. A row with 7,936,727 damage that no one dealt is gone: three stray "hits" the overlay found inside other packets, which it takes only for ids it knows, and only the misread had made those known. And a player seen only through their kills now counts as a player: 731 of their own drain healing counts, and a kill they took the most HP off is theirs, where it had gone to the runner-up. With the overlay started mid-session, such a message could also take "you" away from a player with a small id. Enemy kill messages, every other number and "you" in the 68 recordings stay as they were. [80]

**Boss fights**
- Fixed: at Ludra's last boss, Eternal Ludra had no boss bar, no name and no boss fight. The game data files him (2920772) as a summon, like hundreds of objects around him that carry his name, many of them with his code or his 194,512,500 HP, so the overlay never took him for a boss; unlike a player's summon, he has no owner. Now the HP check that finds bosses the game data doesn't name also judges a summon with no owner at its first HP update: it becomes a boss at 3,000,000 HP or more, unless that update says 0 HP, it has the HP of a boss the game data names (that boss's helpers carry it), or it comes while a boss this check found is being fought (alive, in battle, with an HP update in the last 10 seconds), and then it is that boss's add, like the Fire Temple's Gas Rocks when the overlay missed their boss's spawn. Eternal Ludra passes and shows with his name, his objects stay as they are, and he stays the boss when his spawn comes again. When the group wiped with him at 1.8 %, he came back as a new creature with his HP but a code the game data doesn't know: as before, it gets a boss bar and a boss fight of its own, without a name. When that one had killed the only player fighting it, he came back once more, under the id a player's Fire Spirit had had earlier on the map, and the overlay still takes such a creature for that spirit: pulled, it would have had no boss bar or boss fight, and hits on it wouldn't have counted. Checked with 68 recordings and 45 saved histories: only Eternal Ludra becomes a boss, and every other boss and boss fight stays as it was, also with the overlay started late (every 5 s through the Fire Temple and Watchdog Kwapo histories, every 15 s through all). History entries saved before keep what they had. [80]
- Fixed: at the sword boss event (map 510026), an object with 45,000,000 HP that nobody hits showed in the boss bar as a nameless boss at 0 %. It stayed there for about 30 seconds from its only HP update (0), and was still there when the event boss came up. Its 45,000,000 HP joined the boss shares, so the killed-boss share showed 0 % until the event boss came up. The map's history entry listed it as a second boss. The game data doesn't know the object, so the overlay judged it by its HP pool, and its attacks on players kept its bar up. Now an NPC the overlay first sees at 0 HP never becomes a boss this way. In 68 recordings and 38 saved histories, none of the NPCs first seen at 0 HP was ever hit, and all the others carry the HP pool of a boss on their map, so they already counted as that boss's helpers. Checked with all 68 recordings: of 102 scenes this changes only the one with this object, which loses only this object from its bosses; every other boss and boss fight, and every number, stays as it was. History entries saved before keep it. [80]

**DPS meter**
- Fixed: hits on an NPC the game data files as a summon, with no owner or an NPC owner, didn't count. At Ludra's last boss that left out all of the players' 185,461,007 damage on Eternal Ludra, and elsewhere up to 2.8 % of a run's damage on adds, such as the Sniping Crokas in Krao Cave. Now such NPCs count like any enemy in damage, DPS, shares and details. Hits on a player's summon still don't count, as in the kill columns: the overlay takes a summon for a player's when it links it to a player, to an owner it doesn't know or to another player's summon. A player's spirit the overlay never saw linked to an owner now counts as an enemy: in the recordings, Elementalist spirits hit during the Abyss boss fights (5,047 damage) and a Fire Spirit in Draupnir (111). Boss-fight rows, fight graphs and best runs count only hits on the boss, so of these only Eternal Ludra's new fight changes. Checked with 68 recordings: players' damage goes up by 1,501,623 in 8 of them (1,495,914 of it on Dratona adds in a July dungeon, 1.5 % of its damage), and every boss fight's rows stay as they were. History entries saved before keep their numbers; played back, most of them now count these hits too (Krao Cave, 6 Nov: 2.9 % more at its end). [80]
- Fixed: in PvP, a Divine Aura whose caster the overlay had taken for a summon of an owner it doesn't know counted as an NPC, so destroying it gave a Kill. A summon whose owner is a player's summon now counts as a player's summon too. In 68 recordings this takes 1 Kill off a player in a battlefield recording; nothing else changes. [80]
- Under the hood: nearly two thirds of all hits (108,481 of 169,596 in 68 recordings) come with a 10-byte detail that starts with flag bytes: the hit's action flags, a regeneration amount if there is one, and its direction. Only after these comes the hit's effect. The overlay looked the effect up from the first four bytes, so the game data never saw these hits' real effects, and more than half of those values (56,172) weren't valid effect numbers at all. Now and then the flag bytes matched another skill's effect by chance: 7 hits in 68 recordings. That chance match decided 2 of them, as damage, which is what they are. One landed on an effect that heals and shields, and only the shield part kept that hit from counting as a heal. Now the overlay reads the effect after the flag bytes. The game data now recognizes 108,101 of the 108,481 hits as damage: 108,001 by their exact effect and 100 by their skill. The other 379 still count as damage, as before. Reading it this way changes no number: in all 68 recordings every player's damage, healing, real heal, damage taken and shields stay exactly as they were. [80]

## 20 Nov 2026 · build 79

### In short

- In the Abyss and the PvP boss fights the group frame shows the right distance and arrow for party members who come into sight: they could show up 2,147,483,647 m away with a red arrow until they moved.
- A rare form of a common move no longer puts a player light-years away, and positions no map can have are now left out wherever the overlay reads one.
- The group frame's settings have a **Buffs and debuffs** section with all buff and debuff settings together, and a new one there: **Scroll and food buffs** (Show/Hide).
- The skill monitor shows Earth Punishment and your other debuffs on every boss: on some, like Ferocious Horn Nuakum, it showed none.
- In the Fire Temple, the second boss's helpers no longer show up in the boss bar as extra bosses, 4 or 5 at a time.
- Three new meter columns, off at first: **Kills** (who took most of the HP off each enemy that died), **Last hits** (who landed the killing blow) and **Credited** (your kills as the game counts them).
- Hits of a few skills, such as Ashy Call, Resonance Crush and some boss attacks, now count as damage: they were left out of it, and some showed up as heals.

### In detail

**Group frame**
- In the Abyss and the PvP boss fights, a party member who comes into sight no longer shows up 2,147,483,647 m away with a red arrow. In these areas the game puts one byte more in front of where a player stands as they come into sight, so the overlay read that position from the wrong bytes: always wrong, and nearly half the time (5,927 of 12,984) more than 100 km off, up to light-years. It held until the member moved or cast a buff, so one standing still kept it; 2,147,483,647 is the largest number the distance can show. Now the overlay skips that byte. Checked with 25 recordings: each of the 12,984 times a player came into sight in PvP areas now gives a position on the map, and in the 9,956 times they moved within 2 seconds their next step was close by: half within 1.7 m, all within 42 m, as elsewhere. The 993 times players came into sight elsewhere read as before. [79]
- One rare form of a common move (224 of about 180,000 such moves in 25 recordings, at a world boss and in the Abyss) has a byte more too. Read without it, the player was put somewhere else, mostly light-years away, until their next move. Now it's read like the other moves with such a byte, and puts the player where their move before it did. [79]
- Wherever the overlay reads a position (players coming into sight, moves, the party's positions, where a buff's caster stood, Hidden Cubes), a position more than 100 km out in any direction is left out, as no map is that big. So a packet laid out in a way the overlay doesn't know yet can no longer put anyone light-years away; a player whose position is left out as they come into sight gets one from their next move. A player coming into sight also comes with the direction they face; unless it reads between 0° and 360°, their position is left out too. In the 25 recordings this leaves out nothing. [79]

**Players**
- In PvP areas the overlay reads the server and legion of a few more players coming into sight: of the 12,984 times players came into sight there, 17 had no server before and 2 the wrong one; all of them now agree with the same player's other appearances. [79]

**Group frame settings**
- **Settings → Group frame** has a new **Buffs and debuffs** section with every buff and debuff setting together: **Side** (where they go, until now the row "Buffs and debuffs"), **Buffs cast by you**, **Buffs cast by others**, **Buffs without duration**, the new **Scroll and food buffs**, **Debuffs** and their **Opacity** (until now in this tab's **Visuals** section; **Settings → Visuals** keeps it too). [79]
- New setting **Scroll and food buffs** (Show/Hide, shown at first): with Hide, the group frame leaves out the buffs of scrolls, food and drinks on each member, and of other items you use up, such as potions and talismans, yours and others'; Theostone procs and debuffs aren't affected. The game files all of these as items. In a recording with three scrolls and a meal, the Speed, Courage and Benediction Scrolls and the Artisan's Roasted Fogus all count as such; your class buffs don't. [79]

**Skill monitor**
- Your debuffs on your target, such as Earth Punishment, now also show on a boss whose id belonged to another creature first. The overlay rightly tracks such a boss under an id of its own, with its hits and debuffs, but the target your aimed skill named kept the old id, so none of your debuffs matched. In a dungeon run of 20 Nov this hid Earth Punishment for the whole fight against the third boss, Ferocious Horn Nuakum, while it showed on the first two. [79]

**Boss fights**
- Fixed: the nameless helpers the Fire Temple's second boss brings in during his fight (4, 5 and 4 in a run of 20 Nov, most likely his explosions under the players) showed up in the boss bar as extra bosses, and one became a boss fight of its own. Like the helpers fixed in build 73 they carry the boss's HP pool, but they come in a little under it (22,790,524 to 22,805,235 of 22,809,600), so the exact match missed them. A nameless NPC up to 1 % under the HP pool of a boss of the same map now also counts as that boss's helper while the boss is being fought (hit and not dead); one with the exact pool counts as before, also once the boss is dead. Only a boss in a fight counts for the 1 %, so an idle boss with the same HP pool nearby can't make another boss lose its bar. Checked with 68 recordings and 38 saved histories: only the 23 such helpers in 3 Fire Temple histories change, all to helpers, and no boss loses its bar. History entries saved before keep these helpers, and that extra boss fight, as they were. [79]

**DPS meter**
- New column **Kills**: an enemy that dies in sight counts for the player who took most of its HP off. Their summons' hits count for them; the killing blow counts only up to the HP that was left, and hits after the death don't count at all. Hits of other enemies, such as a boss's blast on its own adds, take HP off but make no one's kill. The game hands out loot by damage counted the same way, a force counting as one side: in a minute of Abyss farming with 78 kills in sight, all 72 drops went to the side that came out on top like this. Adds that the game data files as summons count like any enemy: in a 10-player dungeon run of July they were 101 of the 110 enemies the group hit before they died, and the 110 kills match the game's own count of the run's kills. [79]
- New column **Last hits**: the killing blows, as the game's own kill message names the killer (a summon's kill goes to its owner). In that minute it named the killer of each of the 78. Where the game sends its kill message without a killer, as in some dungeons, the column stays at 0. [79]
- New column **Credited**: your kills as the game counts them for you, every enemy you or your party hit before it died, also out of your sight. Only yours: the game sends no one else's. It sends them in the Abyss and, in recordings from July to October, in dungeons and the open world too. In that minute a Cleric had 6 kills, 4 last hits and 20 credited. [79]
- All three are off at first: turn them on under **Settings → DPS meter → Main window metrics**. A click on a heading sorts by it, each value explains itself on hover, and every boss fight, its Sum row and the history have them too; history entries saved before have none. [79]
- With **Boss battles only**, which stops recording the moment the boss dies, the boss's kill, its kill message and your credit for it, which come a moment later, still count: in the meter, in the boss fight and in its history entry. Credits for enemies killed while it waits for the next pull stay out of it. [79]
- Fixed: hits of a few skills counted as healing or not at all. The overlay took one byte of such a hit for "HP" or "MP", but that byte is only the end of the hit's effect number, so about 1 effect in 128 matched by chance: Ashy Call, Resonance Crush, Hellfire, Haymaker, Roundhouse and two NPC attacks among them. Now the game data decides, as for every other hit. In 68 recordings this was 64 hits (243,219), all missing from damage; now they count like any other hit, in the damage taken of those they hit too, and in the group frame they wear down shields. In two PvP recordings they added 28,769 to five players' healing; in a recording of 8 Nov a boss's attacks on three players (7 hits, 62,417) showed as the boss healing them and were missing from their damage taken; in a minute of Abyss farming 4 hits (16,518) were missing from two players' damage. Healers whose heals landed around such a hit can get a little more real heal, as the hit now accounts for HP its target lost: in one PvP recording two healers gained 1,971 and 2,611. The full HP and MP refill after some boss kills matched by chance too: its HP still counts as healing (5 times in 4 recordings, 174,562), now because of how it's cast, as with a serum, and its MP still doesn't. Potions and serums are unchanged. The playback's **Resources** track listed these hits and the refill as HP or MP gains, and the details' **Resources** part the MP ones; nothing else the overlay reads goes there, so from now on both stay empty. History entries saved before keep these hits as they were, in their numbers and their **Resources** parts. [79]

## 19 Nov 2026 · build 78

### In short

- If a game update again renames the packet with which the game says you've arrived, as the updates of 11 and 18 Nov did, map changes keep counting. With today's game nothing changes.

### In detail

**Map changes**
- If a game update renames the packet with which the game says you've arrived, as the updates of 11 and 18 Nov did, map changes keep counting. When the game has announced a map change, a teleport or a respawn and the known arrival packet hasn't come, the overlay takes as the arrival the first packet it doesn't otherwise read that repeats the announced position, within a minute of the announcement. It switches to the new map right there and notes that packet's code in app.log, so the overlay can be fixed quickly after such an update. Checked against 24 recordings with 47 map changes, teleports and respawns: each time this picked the arrival itself, under all three names the game has used. Most arrivals came within 6 seconds of the announcement, one after 33 seconds. With today's game it never steps in. [78]

## 19 Nov 2026 · build 77

### In short

- Map changes count again: since the game's update of 18 Nov, dungeons, instances and other maps all counted as the map you logged in on.
- On every teleport and respawn the group frame and the Hidden Cubes frame forget the place you left again.

### In detail

**Game update of 18 Nov 2026**
- Map changes count again. The update renamed the packet with which the game says you've arrived, as the update of 11 Nov had done, so since then the overlay noticed no map change after the first map of a session. Entering or leaving a dungeon or an instance, a teleport to another map and a respawn on another map all stayed in one scene on the map you logged in on: the meter's title bar kept that map's name, a boss in an instance was filed under it, no history entry was saved when you left a map, and with **All fights** the time ran on from map to map. Now each map gets its own scene and history entry again, and the group frame's party status starts afresh on the new map. Checked with a recording of four teleports and a death with its respawn: the overlay notices each of them again, where it noticed none. [77]
- Every teleport and respawn, also within the same map, again clears what the group frame and the Hidden Cubes frame knew of the place you left: who was in sight there, and the cubes there. Since the update both kept it, so cubes from the place you left could stay listed. [77]

## 18 Nov 2026 · build 76

### In short

- **Settings → System** shows the patch notes of every version: pick one from the drop-down; yours is marked.
- From 1.0.75 on, each version's notes start with a short summary like this one, then every change in detail.
- Each new release page on GitHub shows its patch notes, and the README links them beside the download.
- The direction arrows of the group frame and the Hidden Cubes tip all the way to show height: straight up for someone right above you, straight down for someone right below.

### In detail

**Settings**
- **Settings → System** ends with **Patch notes**: a drop-down of every version, the newest first, and below it the notes of the one picked, first in short, then in detail (up to 1.0.74 in detail only). The version you have installed says "(installed)" and shows at first. Early builds listed together share one entry, such as "1.0.49–1.0.60". [76]
- The notes come with the program, so they show without internet and always match what you have. They're in English in every language of the overlay; in German, Korean and Chinese a line under the heading says so. Their text can be selected and copied, a line at a time. [76]

**Patch notes**
- From build 75 on, each version's notes start with **In short**, a few lines on what roughly changed, followed by **In detail** with every change as before; build 75 got its short version afterwards, the builds before keep the details only. [76]
- The release page of each new version on GitHub shows its patch notes, those of every build since the release before, and a version can't be released without its short version. The README has a **Patch notes** link beside the download. [76]

**Group frame and Hidden Cubes**
- The direction arrows to your party members and to Hidden Cubes are now drawn as if seen from just behind and a little above you, no longer from high above, and they tip all the way: the more steeply someone or something lies above or below you, the steeper the arrow points up or down (before, it tipped 30° at most). Straight above you, it points straight up; straight below, straight down. For a target at your height the arrow still points up when it's ahead and down when it's behind, and the colours are as before: green above, red below, blue level. [76]
- One weak spot is known: for a target in front of you and somewhat lower, about 20° down when it's straight ahead and more the further it's off to the side, the arrow is seen from its edge and shows only as a thin line; the same goes for a target behind you and somewhat higher, about 20° up when it's straight behind. Arrows to targets at about your height look flatter than before, those to your left and right the thinnest. [76]

## 18 Nov 2026 · build 75

### In short

- With **All fights** the meter's time keeps running between pulls: DPS and HPS sink slowly on the way to the next boss instead of dropping at its first hit.
- Boss fights list no more players than the table's visible rows and scroll the rest: a 20-player event boss no longer stretches the meter.
- Digital twins show the skill levels the game sent in your fights, in italics, and level ranges for stigmas (**Use last battle's skill levels**).
- **Update myself** moves from the meter's title bar into the twin library, also at every start if you like; the library gets a gear for its settings and an adjustable pause between website calls.
- Scenes can be overwritten with the frames as they are now (**Overwrite**).
- Every setting and button in the settings explains itself on hover, and hover texts wrap in a box.
- Fixed: updates deleted the overlay's log, and a change of the Windows clock upset the timing of fights and frames.

### In detail

**DPS meter**
- With **Settings → DPS meter → Meter records** on **All fights**, the time in the bottom bar no longer stands still while nobody fights. It runs from the first hit after a reset or map change until you leave the map, between pulls and after the last boss too, a second at a time, also while you're alone and idle. If the overlay hears nothing from the game for 15 s (the game was closed, say), it stops. Hover over the time to see what it counts. [75]
- DPS, HPS and the other per-second values go by that time, in a player's details too. So they now sink slowly while the group walks to the next boss, instead of dropping all at once when the first hit there lands: damage and healing between pulls always counted, but the time jumped ahead at that hit. [75]
- A history entry saved when you leave the map keeps the time up to then, so the **All fights** entry of a dungeon run reads longer than before and its DPS and HPS lower (a Vakron run: 10:48 instead of 10:02, 7 % lower). Played back, its time runs the same way and ends on the time it was saved with. Entries saved before keep their old time and end at their last hit. [75]
- UHS, the recovery time and the **Buffs** tab in the details still go from the first hit to the last, and **Boss battles only** is unchanged: the time is the pull's. [75]
- A boss fight lists no more players than the table shows (**Settings → DPS meter → Visible rows**); scroll the rest with the mouse wheel over the fight, as in the table. An event or open-world boss with 20 players no longer makes the meter 20 rows taller. This goes for the current pull, the earlier pulls under **Boss fights** and the boss fights of a history entry, and changing the setting changes them at once. Fights with fewer players look as before, and the **Sum** row stays under the players. [75]
- Fixed: when Windows moved its clock while the overlay ran (a time sync, or a change by hand), the overlay timed fights against the wrong clock. The boss bar at the top of the meter could vanish in **All fights** or stay too long, a **Boss battles only** pull could freeze right after it started or too late, a training dummy pull could end at once, and the first seconds after a reset or a switch of **Meter records** were timed wrong. The group frame, the skill monitor and the Hidden Cubes frame went by the wrong time as well (the time left of heals over time and buffs, for example). Changes to the Windows clock no longer affect any of this, the meter's running time included. [75]

**Scenes**
- Each scene has an **Overwrite** button beside **Apply now**. It saves the frames as they are now into that scene, as **Add current scene** would: which are open, folded or closed, where they are and where they take clicks (a scene saved before build 74 then sets those clicks too). The scene keeps its name, its place in the list, its shortcut and the workflows that use it. The first click asks (the button turns into a red **Overwrite?**), the next one overwrites; asking about another scene, or about deleting one, takes the question back. [75]
- A double-click on **Overwrite** or on a scene's trash only asks: a second click within Windows' double-click time doesn't count as the answer, so it takes one more click to overwrite or delete a scene. [75]
- Deleting a scene deletes its shortcut too, and the workflows that use it do nothing until you pick another scene for them; the trash's hover text says so now. [75]
- Fixed: **Add current scene**, clicked during the tutorial, saved the tour's frames as a scene. While the tour runs it does nothing now, and neither does **Overwrite**. [75]

**Digital twins**
- The button that looked you up again (the person with a refresh arrow in the meter's title bar) is now **Update myself** in the twin library, at the left above the list. The line under the buttons says how the lookup goes, as for **Add manually**, or that the overlay doesn't know your character yet, and the lookup shows in the list with its progress bar. The map's name in the meter's title bar has more room now. [75]
- Beside it, **Update myself on overlay start**, off at first (also in **Settings → Digital twin library**): ticked, the overlay looks your character up once each time it starts, as soon as it knows who you play, and a character you switch to later gets one lookup too. Ticked while you play, it looks you up right away. A character already looked up since the overlay started isn't asked for again. [75]
- New in **Settings → Digital twin library**: **Pause between website calls**, how long the overlay waits before each call to the official character website, 0.7 s at first as before, from 0.5 s to 10 s. A lookup takes about 34 calls: about a minute at 0.7 s, and each second more adds about half a minute. A red line under it warns that a shorter pause raises the risk of being blocked by NCSOFT's website. A new pause counts from the next call on, also for lookups already waiting. [75]
- The time a lookup should take now follows that pause, in the details' **Digital twin** tab and under the library's buttons: "about 1 min" at 0.7 s, "about 5 min" at 7 s. Before, it always said about a minute. [75]
- The twin library has a gear in its title line, left of the hand: it opens **Settings → Digital twin library**, as the other frames' gears open their tabs. Like the hand it shows while the overlay has focus, and not while the library is minimized. [75]
- A player's **Digital twin** tab in the details shows skill levels as the game sent them for that player in the fight shown, in italics: live or in a history entry, and for a boss fight opened from its row up to its last blow. The website lists one of a player's three skill setups; the fight shows the one they played, gear and Daevanion included. Where the website's level differs, it's under the skill's name ("Website: 21 (2 from gear)"), and so is a skill the website lists as not equipped ("Website: not equipped"). The skill's hover text gives the numbers at the fight's level and names the fight, and the twin's summary line names it too. [75]
- The game sends a skill's level only with buffs, debuffs, heals and damage over time, shields and passives (a player's passives as soon as they come into sight; with **Boss battles only**, only what it sends during the pull), so skills that only hit or heal keep the website's level, apart from stigmas. Battlefields don't count, as every level reads 20 there, also when the overlay was started inside one. A player without a twin gets a **Skill levels seen in this fight** card. [75]
- A stigma the game sent no level for gets a level range from the fight instead, read from how many of its specializations its hits show unlocked. Stigmas unlock them at levels 5, 10, 15 and 20, and gear and Daevanion never add to a stigma's level, so three unlocked means level 15–19 and four 20+, open as the fifth's level isn't known. Either way it's in italics: if the website's level is inside the range, it stays, with "Fight: 15–19" under the skill's name; otherwise the range shows, with the website's level under the name ("Website: 12"). The hover text names the fight and the range. The ranges go by the hits of what the tab shows (live or a history entry, or a boss fight opened from its row); a level the game did send wins over a range, and without a twin the ranges are on the **Skill levels seen in this fight** card. [75]
- In the twin library, a snapshot's skills, on its tab and in the comparison, show the levels of your last boss fight with that player, in italics, and the comparison's differences and **Biggest differences first** go by them. Stigma ranges come along, from the hits of that fight alone. In the comparison a stigma shows as on its tab: where that's the range (the website's level outside it), it has no difference, and where the reference shows a range the others in that row show their levels. For **Biggest differences first** a range counts as the website's level moved into it (12 against 15–19 as 15). A player whose snapshots sit in more than one column keeps the website's levels there, so you still see what changed between them. Each boss fight or training dummy pull that ends while the overlay runs counts, a wipe too, but not history entries; a later fight replaces a player's levels. [75]
- **Use last battle's skill levels**, on at first, turns these levels and ranges on and off: a check box at the top of the details' **Digital twin** tab and of the library's twin and comparison tabs, and a row in **Settings → Digital twin library**. Off, every skill shows the website's level again. [75]
- The **Specializations seen in this fight** card now leads with the specializations a skill's hits showed; "none" only shows under "also seen" for such a skill, as some hits of a stigma come without them, and there can be more of those. That a stigma's number shows how far its specializations are unlocked is confirmed now: wherever the game also sent the stigma's level, the number matched it, bar a few hits in crowds. [75]
- Fixed: in the library's list, a long character name ran into the class; it ends in "…" now and shows in full on hover. The German heading **Ausrüstungswert** is no longer cut off. [75]

**Settings**
- Every setting and button in the settings window explains itself on hover now: what it does and, for most settings, how it's set at first (**Compact main numbers** and **Target status bar**, for example). That goes for the meter's columns and player names, each frame's rows (also in **Visuals** and **Audio**), the hotkeys, scenes and workflows, **Start the tutorial** and **Update now**. They show on a greyed-out button too, such as **Save recorded packets…**, and on the faded tab of a frame that's off. In the twin library, **Add manually**, **Look up and add** and the cross have hover texts now too. [75]
- Hover texts are a box now instead of one long line across the screen: they wrap at about 380 wide (wider with the UI scale or the frame's **Scale**) and have a little more room around the text. This goes for every hover text of the overlay; those of skills and buffs and the fight graphs' legends keep their own layout. [75]
- The Traditional Chinese interface calls the overlay 覆蓋層 everywhere; some texts, the tutorial's among them, said 浮動視窗 or 覆蓋視窗. [75]

**Settings and files**
- Fixed: in the downloaded version, the overlay's own log (app.log) went into its program folder (current), which every update replaces, so each update deleted it. It now goes into the logs folder beside settings.json, in the folder you start Aion2Heal.exe from (the one with Update.exe), where a packet recording also waits until you save it. [75]
- The skill levels the twin library shows from your fights are kept in seen-levels.txt in the twin-library folder, beside notes.txt: for each player, those of your last boss fight together. [75]

## 17 Nov 2026 · build 74

**DPS meter**
- The pin at the meter's bottom right is now a hand, and the three display modes (interactive, click-through with its faded look, and hidden) are gone. Instead the meter has **Clickable without focus** like the other frames, on at first, also in your settings from before: the meter takes clicks while the game has focus, as it did in interactive mode. Turned off, the mouse goes through the meter to the game while the game has focus, through the ping graph and the details too, except over the meter's title bar while its **Title line always clickable** is on, as it is at first (see **Frames**): a click there gives the overlay focus, and the whole meter takes clicks again until you click into the game. [74]
- The hand shows while the overlay has focus: a hand while the meter is clickable without focus, crossed out while it isn't. A click on it switches the setting, and its tooltip says which it is and what a click does. The setting is also in **Settings → General** (with the other frames), **Settings → Visuals** and **Settings → DPS meter**. [74]
- The meter always keeps the opacity you set (**Settings → Visuals → Opacity**): it no longer fades while the mouse goes through it or is over it, and neither does the ping graph below it. **Settings → DPS meter → Click-through title bar**, which hid the title bar while the meter was click-through, is gone too: the title bar always shows. [74]
- The **Display mode shortcut** (**Settings → Hotkeys**) is now **DPS meter: clickable without focus** and switches that setting, like the hand. Keys you had set for it stay. [74]
- Each boss fight can have a **Sum** row under its players, from two players on. Every column shown is added up over the fight, the aggro, stagger and boss columns give the group's share, and the recovery time is worked out as in the bottom bar (your group only). It keeps up with the pull live, and the earlier pulls under **Boss fights** and the boss fights of a history entry have it too. It explains itself on hover. It's off by default; turn it on with **Settings → DPS meter → Add boss sum row**. [74]

**Frames**
- Every frame has the hand now, in its title line left of the eye: the group frame, the skill monitor, the fight graphs, the Hidden Cubes and the twin library. Like the meter's it shows while the overlay has focus (also when the frame is minimized), a hand while the frame is clickable without focus and crossed out while it isn't, and a click on it switches that frame's **Clickable without focus**. [74]
- A click on a title line folds the frame (or the meter) only while the overlay already has focus: the click that brings the overlay to the front from the game just gives it focus, so clicking the meter's title bar to focus the overlay no longer folds the meter. Nor does that click switch a hand, though it lands where the hand appears as the overlay gets focus (at the meter's bottom right, say). Dragging works as before, and the eye still folds with one click. [74]
- Every frame has a new setting, **Title line always clickable**: the DPS meter, the group frame, the skill monitor, the fight graphs, the Hidden Cubes and the twin library. It matters while the frame isn't clickable without focus. On, the frame's title line still takes clicks while the game has focus, so a click there gives the overlay focus (without folding the frame), and the rest of the frame lets the mouse through to the game; a folded frame is only its title line, so it takes clicks then (the folded meter keeps its bottom bar, which still lets the mouse through). Off, the mouse goes through the whole frame. It's on for the DPS meter, whose title bar always took clicks, and off for the other frames, also in your settings from before. It's in **Settings → Visuals** and in each frame's own tab, under **Clickable without focus**. [74]

**Scenes**
- Each scene's frames have two more columns, **Clickable without focus** and **Title line always clickable**, with a check box per frame (the settings window is a little wider for them). Adding a scene, saving it again under its name and the **Save scene** shortcut keep both settings of every frame, and applying the scene (with **Apply now**, its shortcut or a workflow) sets them. Scenes saved before have a dash in those boxes: they leave the settings as they are until you tick or untick a box. A click goes from unticked to ticked to the dash and round again. [74]

**Skill monitor**
- The time left of your debuff on your target is easy to read now: light violet on a dark square in the middle of the slot. Before, it was violet straight on the icon and got lost on purple and bright icons. [74]
- A gear in the title line, left of the hand, opens **Settings → Skill monitor**, as the gears of the group frame, the fight graphs and the Hidden Cubes open their tabs. Like the hand, the eye and the cross it shows while the overlay has focus; while the monitor is minimized it's hidden, like the other frames' gears. [74]
- Hovering a skill in **Settings → Skill monitor** (its icon, its name or its row; the ticks keep their own hover texts) shows what it does, as the game words it (in English), like the buffs in the group frame: with the numbers at your level of the skill when your digital twin has been looked up, otherwise as a range from level 1 to max ("by 10.5–22.5%"). The line below says which levels the numbers are for. [74]

**Fight graphs**
- When you fold the fight graphs, the title line now names the metrics the pull shown set a new personal best in, in the banner's gold after the frame's name (for example "Fight graphs ★ DPS · HPS"). Hover over them to see the full banner with the values. A first kill of a boss adds nothing there, since there was no earlier best to beat. If the frame is narrow, the list is shortened with "…" and the hand, the eye and the cross stay where they are. It's on by default; turn it off with **Settings → Fight graphs → New best runs in the title line**. [74]

**Digital twins**
- A twin's skills are now grouped under their own titles: active skills, passive skills and stigmas. This applies to a single snapshot, to the comparison and to the Digital twin tab in the details. With **Biggest differences first** on, the comparison sorts each group separately. The line under a skill's name no longer repeats its kind ("Active", "Passive", "Dp"): it only says **not equipped** for an active skill or stigma that isn't equipped, and is left out otherwise (passives can't be equipped). [74]
- The drop-down boxes of the twin library (**Reference** in the comparison, and region and server under **Add manually**) open from a click anywhere on them. Before, only their arrow opened them. [74]

**Settings**
- The **Hotkeys** tab explains itself at the top: how to set or change a shortcut (click its row, then press Ctrl, Alt, Shift or Win together with one more key; Esc leaves it as it was), how to clear one (the × at the row's right), why a row can stay on Press keys… (another row or the row itself has the keys, Windows or another program uses them, or the key isn't supported; keys another row has must be cleared there first), and that shortcuts work in every program while the overlay runs, so pick keys you don't need elsewhere. [74]

## 16 Nov 2026 · build 73

**Tutorial**
- A short tour of the overlay. The "?" in the meter's title bar starts it until you've been through it once; after that **Settings → General → Start the tutorial** starts it again. In 21 steps it rings each part it's about (the meter's rows, sorting, UHS, a player's details, the boss fight, history and playback, ping, click-through, the frames, the group frame and its loot bag, the skill monitor, the fight graphs, the digital twins, scenes, workflows and hotkeys) and explains it on a card beside it, with Back, Next and End tour. [73]
- It shows a made-up fight: HappyCat (a cleric, "you" for the tour), TankyBear, FlameFox and AngryRaccoon kill Vakron. While the tour runs, the fight is an entry in the history that can be played back but not renamed, exported or removed; the group frame shows the group as it stood at the kill, and HappyCat is a twin in the library. None of it is saved. When the tour ends, the entry and the twin are gone, and the frames, the history entry you were looking at and the overlay's mode are as they were. Workflows and scene shortcuts wait while the tour runs, and should the overlay close mid-tour, the next start puts the frames back. [73]

**Frames**
- A click on a frame's title line folds it or brings it back, like its eye; dragging the title line still moves the frame. In frames you can drag by any spot, only the title line folds them. This works for the meter, the group frame, the skill monitor, the fight graphs, the Hidden Cubes and the twin library. [73]

**Meter**
- The ping graph stays open and in front of the game: clicking into the game or switching the overlay to click-through no longer closes or hides it. It closes when you click the wifi icon again or fold the meter; while the overlay is hidden it hides too and comes back with it. It stays in front of the other frames too. While the overlay is click-through, the mouse goes through it to the game. It now sits under the whole meter and moves with it as the meter grows. [73]
- The ping graph is as see-through as the meter now: **Settings → Visuals → Opacity** fades it and fills it in the way it does the meter, also while you move the slider, and while the overlay is click-through it fades with the meter. Before, it stayed nearly solid. It grows and shrinks with the UI scale like the meter, as before. [73]
- New **recovery time** column (Rec.): a player's UHS ÷ the damage they took, how many seconds damage stayed unhealed on average (2M UHS for 400K damage taken is 5.0s). Below 10 s it shows tenths (0.1s, 5.0s), from 10 s whole seconds (13s). It shows by itself while you play a Cleric (Auto; Show or Hide under **Settings → DPS meter → Main window metrics**) and sorts like the other columns. Someone who took no damage, or whose missing HP the overlay can't know (players outside your group), shows "–" and comes last whichever way you sort. [73]
- The bottom bar shows the group's recovery time left of the UHS total, with the recovery time column; players outside your group are left out of it. The recovery time, UHS and DPS totals there explain themselves on hover. [73]
- **Settings → DPS meter → Scene mode** is now called **Meter records**, with **All fights** (was Standard) and **Boss battles only**, so it isn't mixed up with the Scenes tab. [73]
- With **Boss battles only**, a new map starts the meter empty too, as with All fights, and its first boss pull fills it. Before, the meter kept showing the last map's boss fight until the next pull; that fight is in the history. [73]
- Fixed: extra rows with a class icon and a number instead of a name. They were summons (Elementalist spirits, Sorcerer Bittercold Wind) whose owner the game never sent because you were far from your group at a pull (the Fire Temple's first boss, 80–250 m away). With two players of that class in the group the overlay can't tell whose they are, so they show in no row now. Their damage, about 3 % of their owners' in that fight, goes to neither owner. A player taken for such a summon before their name arrived shows normally once it arrives. [73]

**Scenes** (a new tab in the settings)
- A scene keeps which frames are open, folded or closed, and where they are. **Add current scene** saves the frames as they are now under a name. Each scene lists its frames with Open, Folded or Closed to change later, and has **Apply now**, rename and delete (click twice). [73]
- Each scene can have its own shortcut (**Scene shortcut**, also under Shortcuts as "Apply scene: …"). Pressed in game, it opens, folds, closes and moves the frames as the scene has them. The **Save scene** shortcut asks for a name and saves the frames as they were when you pressed it; a name you already have saves that scene anew. [73]
- A scene that opens the twin library doesn't take the focus from the game, and the name prompt gives it back after Enter or Esc. A place off every screen (a window minimized to the taskbar, a monitor since gone) is neither saved nor applied. [73]

**Workflows** (a new tab in the settings)
- A workflow applies one of your scenes when something happens in game: a boss fight starts (the first pull while none is on), a boss fight ends (the last pull that was on is over) or you enter a dungeon. Workflows can be switched off and on, and deleted (click twice). [73]
- Dungeons are the maps 600000–699999 (Krao Cave to Vakron Sky Island, their hard modes, Ludra, the temples) and the tiered instances 910000–919999 ("Nightmare Altar (Easy)" to "(Hell)"). Towns, fields, the Legion airships and the Shugo Festival's maps don't count, and a training dummy starts no boss fight. [73]

**Group frame**
- A loot bag above the right end of the HP bars shows whether your share of the boss is enough for its loot. Red: at your pace you stay under it. Yellow: not there yet, but your share of the damage dealt so far would get you there at the kill. Green: reached. With a boss and its adds (boss-kind NPCs pulled during the fight) the boss counts. After a kill it shows the final result until the next pull or map, after a wipe nothing; while the boss's HP isn't known, yellow at best. Hover over it for the numbers. [73]
- The title line is laid out like the rows now: the boss alert banner runs across the HP bars, up to the loot bag, and reads a little shorter ("⚠ Boss targets you"). The eye and the cross take room only while the overlay has focus. [73]
- The share the loot needs is 3.5 % at first and goes in 0.5 % steps; the warning can be switched off. Both are under Settings → Group frame and General (**Boss participation (loot)**). [73]

**Skill monitor**
- Your debuffs on your target: while a debuff of yours is on it, its skill's slot gets a violet frame (the violet the group frame marks debuffed members with) and the time left in violet in the middle. A skill that also buffs you (Earth Punishment with its Earth's Blessing) keeps its gold ring outside, with the violet frame inside it. **Settings → Skill monitor** has a third column, **Debuff**, with Select all and Clear all; all skills are ticked at first. [73]
- The game doesn't tell the overlay which target you've selected, so your target is the one your last aimed skill went at: selecting another without casting at it doesn't switch, and skills aimed at yourself don't count. Only debuffs you cast yourself show, not yet those of your Elementalist spirits. After a meter reset or on a new map, a debuff shows again once it has run out and is put on anew; recasting one that is still on doesn't bring it back. [73]

**Boss fights**
- Fixed: nameless helpers of a boss, missing from the game data and with the boss's own HP (Vakron's, Ketu's, Bakarma's), showed up as extra boss bars for a while, some at 0 %, and the boss share column counted their HP too. A helper whose HP matches a boss of the same map no longer counts as a boss; a boss the game data doesn't know yet (after a game update) still gets its bar. History entries saved before keep them in their playback. [73]

**Fight graphs**
- A **recovery time** graph and overview line: the UHS so far ÷ the damage taken so far, second by second. As with UHS, a cleric's overview line is the whole group's (Rec.*). [73]
- Best runs also keep your pull with the shortest recovery time (a cleric's by the group's), and the **Best runs** and **Stored runs** tabs have a column for it; the frame is a little wider for it. It can pick the best pull too (**Best pull by**). Pulls kept before have none: they show "–" and come last whichever way you sort. [73]
- With **Each party member** on, the legend lists your group as soon as the group frame has their names, before a dungeon's first pull, so you can pick whose curves to show beforehand. Whom you hide stays hidden, by name and server: through every pull and boss, in the next dungeon or after a requeue with some of the same players, and after a restart; a new player shows. Before, a member came into the legend only once they had acted in the pull, and each boss started with everyone shown again. [73]
- Fixed: a history entry saved at a map change showed an empty overview, with no You curve and no best line. The game sends your character's id for the next map just before the old map ends, and the entry took that id, which never fought, for you. New entries keep you; entries saved before find you by your name and server when they're imported or opened, and the meter marks you (⭐) in them again. [73]

**Digital twins**
- In the comparison, a lower cooldown or MP cost counts as better now: -6 % against the reference's -2 % reads -4 % in green. "Cooldown Reduction" stays better the more there is. [73]

**Settings**
- A build that Velopack didn't install (a local one) shows its version under System too. [73]

## 15 Nov 2026 · build 72

**Meter**
- The meter does less on each refresh. While the same players fight in the same language it no longer looks every name, class icon and map up again (nor in the open details), and the earlier pulls in the list below the table are filled in again only when something they show can change. On its own, the meter does 17–30 % less UI work. [72]
- A row that moves up keeps what it has: when a player rises in rank or a row above leaves, the row keeps its value widths, a long name scrolls on where it was, a row fading in goes on fading in, and an open value tooltip stays open. Before, such a row was built anew. The same goes for the skill tables in the details (the Damage table's value / rate pairs stay put) and the lists in the playback window. [72]
- As rows now keep their widths across the pulls of a scene, a value column that grew wide in one pull stays that wide in the later ones, so a long name may scroll where it fitted after a reset before. A click released within about a frame of a rank change now opens the details; one released later is lost, as before. [72]
- Fixed: when a map change pushed the history entry you were looking at out of the 10 kept, the meter went on showing it until you clicked **Live**. It goes back to live now, with everything the Live button switches: the open details (cleared if the player isn't in the live table), the boss sections and the target status bar. [72]

**Frames**
- What you can't see costs far less. A minimized group frame or skill monitor no longer builds its rows until it shows again, then with current rows from its first paint; the boss alert still sounds, and auras and cooldowns are still tracked. The fight graphs no longer work out a pull that's still going on while they're minimized or on another tab, and animations that aren't drawn pause (the boss bar and the row highlight while the meter is folded or minimized, the cooldown rings while the skill monitor is minimized). With every frame minimized the overlay does 60–75 % less UI work. [72]
- The group frame needs far less temporary memory on each screen refresh, and makes its aura tooltips only when you hover an icon. [72]
- Fixed: a buff's tooltip in the group frame could name the wrong caster. With **Buffs cast by others** on, or after switching to another of your characters, a second caster of the same buff at the same level got the first one's name; the numbers were right. Each names its own caster now. [72]
- After a language switch, the group frame's aura tooltips (names, level notes, the specialization prefix, "Effect of …", the "picks unknown" note, the name of an unknown skill) change on the next frame; before, only once the frame was opened again. What an effect does stays in English, as before. An aura that came up while the group frame was minimized gets its texts when the frame shows again. The "Hidden Cube" label in the Hidden Cubes frame follows a language switch on the next frame too; before, a cube that stayed in view kept the old language. [72]

**Fight graphs**
- Shown again while its pull is still going on (un-minimized, or back on the **Fight graphs** tab), the frame shows its last graphs for 1–3 screen refreshes, until the new ones are worked out (if those were an earlier pull's, they keep its own best line and time axis meanwhile); before, they were at most a second old at that moment. A pull counts as going on until it's a kill or a reset, or until it ends 5 minutes after the boss's last action (build 71). [72]

**Start-up**
- With Windows or the overlay in another language than English, the overlay loads its game data (skills, NPCs, maps) for one language at start instead of two, and it loads leaner in any language. On a German Windows loading the game data needs 36–40 % less temporary memory, and the game data then takes about 7 MB instead of 11.6 MB; on an English Windows 14 % and 17 % less. [72]

**Digital twins**
- Deleting ticked snapshots reloads the twin library once instead of once per snapshot, and a reload reads only the files written since the last one. [72]
- With the library window open, a snapshot that becomes unreadable without being written (after its file's rights changed, or when OneDrive made it online-only while offline) stays listed until the window is opened again. Before, the next reload dropped it. [72]

**Capture**
- While the overlay waits for the game, looking for it costs next to no CPU: 0.08 ms a second instead of 21–32 ms (under 0.01 % of a core instead of 2–3 %), and in game 0.25–0.28 ms a second instead of 4.7–6.9 ms. This needs Windows 11 24H2 or later; an older Windows looks for the game as before. [72]
- Fixed: the game port indicator could stick on "Waiting for game ports", or stay ready after the game closed, until the game's next port change; and a game process starting or ending at the wrong moment could end the capture until a restart. [72]

**Builds 70 to 72 together** (against build 69, replaying recordings of real play)
- The meter's work every 40 ms takes 30–40 % less time, and the meter alone does 28–33 % less UI work. [70–72]
- With the skill monitor, the group frame and the fight graphs shown, the overlay does 30–47 % less UI work; the group frame's part needs 1.8 KB of temporary memory per screen refresh instead of 26 KB. With every frame minimized it does 62–78 % less. [70–72]
- With the fight graphs open through a session, the overlay's memory peaks 59–68 % lower (153–170 MB instead of 388–478 MB, the windows themselves not counted), and after a 21-minute session the live scene holds 52 MB instead of 72 MB. [70–72]

## 15 Nov 2026 · build 71

**Boss fights**
- A boss you hit and then leave (in the open world, say) no longer keeps its fight open until the next map change. Once the boss has done nothing for 5 minutes (no hit on it, no hit by it, no aimed cast), the pull ends as a failed attempt at its last action, live and in the history, and its numbers stop there: duration, damage, healing, damage taken, UHS, the DPS check, the fight-only details and the fight graphs. It can show under the boss bar as a wipe does, with the DPS-check gap when a time limit is set. Before, such a pull took in the rest of the session's time and healing, and the meter worked it out again on every refresh, which cost more and more as the session went on. [71]
- Hitting that boss again starts a new attempt: the death counts beside the group frame's names start over, and a kill is a best run only if that attempt took at least 90 % of the boss's HP. [71]
- Fights in which the boss acts at least every 5 minutes don't change: in the 23 pulls of the recordings checked, the longest quiet was 228 s. A boss that waits its turn for longer than 5 minutes gets two attempts, so its kill may miss its best run, or the second attempt counts as a best that leaves out the wait; a boss-type add that never dies shows as a failed attempt 5 minutes after its last action. [71]

**Meter**
- Fixed: with names hidden, the overlay could crash when a new player came in while the meter numbered the hidden names, mostly in Boss mode. [71]

**Player details**
- The live details no longer hold back events after the first enemy cast aimed at a player or the first stagger of a scene. From then on, new events often waited for the next full refresh (on 26–36 % of the refreshes in the recordings checked): heals on players at full HP, HoT ticks, shields between hits. They show at once now, and totals and per-second values no longer dip and jump back. [71]
- The Buffs tab works its uptimes out in 38–62 % less time (in two of three recordings; in the third the gain is small). [71]
- Closing a player's details frees what they held, 5–10 MB for the busiest player of a session; opening them again fills them anew. [71]

**Fight graphs**
- After you pick another pull, the graphs keep showing the one before, with its own best line and legend, until the new one is worked out (10–40 ms). Before, the old pull's curves could show for a moment with the new pull's best line. Picking the shown pull again in that moment keeps it, a click in the legend or the settings then takes effect when the new pull is there, and a setting switched and switched back in that moment (Overhealing, say) keeps the curves shown; before, the other setting's curves could stay for up to a second. [71]
- The dotted best line comes with a pull's first graphs; it was missing from them. [71]
- Fixed: **Compare** could fail, most likely closing the overlay, when a ticked best run had just been dropped from the best runs. It compares the other runs now, or does nothing. [71]
- Moving the mouse over a graph redraws only the hover line and its dots, not every graph: 26–67 % less time and about half the temporary memory per move (three quarters less after the Comparison tab was open). [71]
- **Stored runs**: a pull stored with **Store run** while it was still going on, or while its kill was being saved as a best, is one entry if it becomes a best, not two. [71]
- When the best runs' list (index.json) can't be saved, for example while another program holds it, runs that drop out of it keep their file, so every run listed at the next start opens; before, one could say "This run's history entry couldn't be read." Once a later save works, a kept file stays in the folder, unlisted. [71]

**Playback**
- Opening a history entry in the playback window needs 62–81 % less CPU (0.08–0.13 s instead of 0.27–0.56 s for the biggest scenes measured): it no longer replays the whole entry a second time in the background, which nothing used. [71]
- In a history entry, jumping forward on the timeline takes 1–2 ms instead of 60–90 ms (in 10 s steps), as it goes on from where it is instead of replaying from the start; jumping back to the start in 10 s steps takes 26–70 % less time in all. Playing needs 80–88 % less temporary memory (3 minutes at 60 Hz: 166–180 MB instead of 850–1,430 MB), and the event list reads its events in 96–98 % less time. [71]
- A click or drag on the timeline moves the playhead and the time at once, and frames that come in during the jump no longer move them; before, a drag showed nothing until the pointer rested. The ±1 s and zoom buttons pressed during a jump act from where it goes: paused at 10 s, +1 s right after a click at 50 s goes to 51 s, not 11 s. The event-step buttons still step from the frame shown before the jump: pressed during one, they take the playhead back to the event next to where it was. [71]
- The strips are drawn again when a frame moves a zoomed view while the window is loading; they stayed as they were. [71]
- Playing a live scene no longer takes the meter's pending changes, which left the meter showing only every fourth or fifth of its refreshes while it played. The window's own refresh (four times a second) and jumps in a live scene still take them, so the meter can still skip a refresh then. [71]
- A history entry's playback no longer applies its frame once more when that unused replay in the background ended (0.3–0.7 s after opening, several seconds for long boss scenes): a timeline zoomed with the mouse wheel right after opening stays zoomed, and a jump or step that ends at that moment keeps its frame. A live scene's playback applies its frame once instead of twice when the scene ends. [71]
- An error in the status line right after opening (an event list that a damaged history file can't give, say), or when a live scene in the window ends, stays until the next frame change; before, the extra frame replaced it (after opening, with "Paused"). [71]

**History**
- The overlay keeps its record of the session's packets, from which history entries, best runs and the fight graphs are made, in a more compact form: after a 21-minute session the live scene holds about a quarter less memory, and a large history file (79 MB) takes 417 MB instead of 644 MB once read. [71]
- A long session on one connection no longer grows: played three times over, the overlay's memory stayed at 66 MB, where it grew from 73 to 76 MB. [71]
- A history entry made of a scene that goes on (a best run, **Store run**, the boss scene Boss mode keeps) no longer takes in real-heal or stagger credits that come in after it, so its details agree with its totals. [71]
- Fixed: after a stored or best run of the live scene was opened from the fight graphs and the scene then went into the history at a map change, removing the map-change entry and opening the run again added a second, identical row. Now it adds none. If the run's own entry was the one that went (removed, or the 11th dropped), the history shows the map-change entry, the whole scene, instead of bringing the run's entry back. [71]

**Settings and files**
- The last settings change before closing the overlay is no longer lost when settings.json is held by another program at that moment: the overlay tries again as it closes, up to 5 times within 250 ms. [71]
- Packet recordings (Settings → System) reach the disk every second, so after a crash, or ending the overlay in Task Manager, only about the last second is missing; before, about the last 100 KB of lines, and a short recording stayed empty. The files are 0.1–0.3 % larger. A write that Windows refuses (a virus scanner can cause that) ends the recording, as a full disk does, instead of going on into a broken file, and the packet still reaches the meter. [71]
- The times in app.log look the same whatever the Windows region (2026-11-15 21:30:05.123): a Finnish region wrote dots, a Thai one the year 2569. [71]

## 15 Nov 2026 · build 70

**Fight graphs**
- The fight graphs frame no longer makes the overlay stutter during a boss pull. It used to work the whole pull out again every second, 7–9 ms each time with 21–40 MB of temporary memory, and the overlay had to stop for a full memory clean-up about every 2 seconds. Now each refresh adds only what came in since the last one, usually in under 0.1 ms: over a 21-minute session with seven bosses that is 3 full clean-ups instead of over 600, and under 1 GB of temporary memory instead of 34 GB. The graphs are the same, value for value. [70]
- Showing a history entry's pulls in the graphs, or comparing runs, needs about 80 % less temporary memory. [70]
- Fixed, and rare: when the map changed, the battle was reset or, in Boss mode, the next pull began just as the graphs were worked out, the new scene's first hits could count into the old pull for a second, in the graphs and in a live boss fight's details; when such a change came just as a kill was worked out, the kill could be kept as a best run with the next scene's numbers or history entry. Such a refresh shows no events for that second now, and such a kill is left out of the best runs, with a line in app.log. In Boss mode, **Store run** clicked within a second after the next pull began stores the pull before without its curves, which is still not a usable run; it used to put the new pull's first hits in them. [70]

**Capture**
- Downloads, streams or Steam next to the game no longer hold up the capture. The overlay read through such a connection's data again with every packet that came in, up to half a second for a single packet, and meanwhile the queue it shares with the game's packets could overflow and lose some. Now it reads only what's new: at most about 9 ms for a packet, and about 90 times less CPU per MB of such traffic. [70]
- A packet the overlay can't make sense of no longer stops the capture for the rest of the session, which froze the meter until a restart. It's skipped and noted in app.log ("Capture skipped …", at most every 10 s, and once more when the capture stops). Only if 1,000 packets in a row fail, with none read in between, does the capture still stop as before, with its indicator red; that has never been seen. [70]
- Fixed: a malformed cast packet (0x0238) froze the meter, the frames and the fight graphs until a restart, and a cut-off 0x4536 (someone coming into sight) ended the capture. Now the cast gets no cooldown entry and the cut-off packet is ignored. [70]
- Combat packets of 126 bytes or more are read now; they were dropped or lost a byte. None were in November's recordings. [70]
- Fixed, though never seen in the data: a compressed batch inside another could garble the rest of the outer batch, and a summon packet without an owner (0x4036 inside another packet) could mark another NPC, even a boss, as a summon. [70]

**Player details**
- The player details open in about a third of the time (0.35–0.65 s instead of 1.1–1.9 s, opening them again) with a quarter of the temporary memory. They look exactly as before. [70]

**Settings**
- A closed settings window is let go. Each window opened and closed used to stay in memory (about 20 MB) and went on reacting to every change: after ten opens, a language switch took 11–12 s. Now closed windows don't react, the open one rebuilds its rows once on a language switch instead of six times, and it opens with about 40 % less temporary memory. [70]
- Fixed: on the **Hotkeys** tab, the "None" of an unset **Minimize all frames** shortcut stayed in the old language after a language switch. [70]

**History**
- History files are read 18–40 % faster, when you import one or open a best or stored run, with less than half the temporary memory; writing one (an export, a best or stored run) needs about 30 % less. The files are the same, byte for byte. [70]
- Opening or comparing stored runs in the fight graphs no longer holds up the overlay for 10–35 ms per run: the file is read in the background. [70]
- At a map change the overlay makes the scene's history entry in about 2 ms instead of 17–19 ms (a 21-minute scene), time in which the capture had to wait. [70]
- Importing a file that's broken inside its first entry gives a shorter place in the error message: it ends at the broken entry, not at the field inside it, and names the entry's type. A cut-off file or a single bad value still gives the same line and position; a hand-edited value with two errors now reports the second, a syntax error, at its own position. [70]

## 14 Nov 2026 · build 69

**Training dummies**
- Hitting a training dummy makes a pull of its own, like a boss: it starts with your first hit (your summons' count too) and ends when you pause for the cut-off (5 s at first), or when its length is up. Other players' hits on it neither start nor extend one. A dummy can't die (it stops at 1 HP and is full again a moment later), so its HP plays no part: no boss HP, no DPS check, never a failed attempt. [69]
- The pulls are in the meter's fight list as "Dummy #1 (Training Scarecrow)", from the second pull on a dummy with its number ("run 2"). The newest stays in the section under the bar until the next pull, so you watch the one under way. A row's details give your damage per skill from your first hit to your last. In the fight graphs they're pulls like any other: your DPS second by second, **Store run**, the comparison. [69]
- Settings → General → **Training dummies**: **Pull length** (until you stop, or 0:30, 1:00, 2:00, 3:00 or 5:00) and **Ends after a pause of** (2 to 30 s). With a length set, a pull ends when it's up, and hitting on starts no new one until you pause for the cut-off. [69]
- Personal bests on dummies: a pull that ran its full length can be your best, by damage alone and against pulls of the same length only (each length has its own best), with the dotted best line and the banner as for bosses. All dummies share their bests, so it doesn't matter which one you hit: the Training Scarecrow and the Melee Training Scarecrow take the same damage, hit for hit. In the runs tabs they're all "Training dummy". Pulls set to run until you stop aren't bests. [69]
- A dummy the overlay didn't see appear (it was there before the overlay started) is recognized when it fills up again from 1 HP; its first pull starts with your first hit after that. [69]

**Meter**
- An overlay started after you logged in knows you from your first two skills now. It used to wait for a map change or for you to take damage, and at a dummy neither comes: it made no dummy pulls, and with one other player of your class around it took you for their summon and listed your hits under them. [69]
- Beside your ping in the bottom bar, in brackets: what 99 % of your pings in the last 2 minutes stayed at or below, as in "23 ms (41)". The game measures your ping every 10 s, so that's the highest of the last 12 or so. [69]
- A click on the ping (or its wifi icon) opens your ping over the last hour below it, 10 minutes at a time: the mouse wheel or dragging moves along the hour (wheel up or dragging to the right goes back in time), the pointer shows a moment's ping, and the 99 % value is drawn too, dashed. Gaps are times without a ping (a loading screen, no capture). [69]

**Windows**
- The settings, the twin library and the alert sound editor follow **Topmost mode** (Settings → General) like the frames: with "While game is active" they're on top of the game, but no longer in front of every program you switch to. Before, they were always on top. [69]

## 13 Nov 2026 · build 68

**Fight graphs**
- The pull to show, **Store run** and **Hide overview** sit in a row under the tabs now, like the dungeon in the runs tabs: in the header, the pull's box ran into the tabs and the buttons beside it. [68]

**Settings**
- The Visuals tab has each frame's **Clickable without focus** too, under its size and opacity: the group frame, the skill monitor, the fight graphs, the Hidden Cubes and the twin library. It's the same setting as in the General tab and the frame's own tab. [68]

**Program file**
- The exe names **rassau** as its company (in Explorer's tooltip and its properties, where it said Cloris), the one responsible for this version; cloris-chan is still credited for Aion2Flow in the README and the third-party notices. [68]
- Released exes carry their version as their file version (1.0.68.0 for version 1.0.68) instead of 1.0.0.0. [68]

## 13 Nov 2026 · build 67

**Frames**
- Every frame has an **eye** and a **cross** at the top right of its title line (while the overlay has focus, like its gear): the eye minimizes the frame to that line, a click on the shut eye brings it all back, and the cross turns the frame off (the twin library's closes it). Each frame remembers whether it's minimized. The DPS meter has the eye too, on the right of its title bar, in place of its fold arrow and the click on its title (dragging the title only moves the meter now); folded, it shows its title bar and bottom bar as before. [67]
- **Minimize all frames**, a new shortcut: every frame minimized and the meter folded, or with all of them minimized all back again. The shortcuts have a tab of their own in the settings now, **Hotkeys**, with the battle reset and the display mode too. [67]
- The meter's title bar is the overlay's navigation: buttons turn the group frame, the skill monitor, the fight graphs and the Hidden Cubes on or off (in gold while on), beside the twin library's, which is gold while the library is open (minimized too). They're narrower than the other buttons, and the meter is 34 px wider at its narrowest, so the map's name keeps some room beside them and the eye. [67]
- The **Hidden Cube** finder is a frame of its own now, away from the group frame: put it wherever you like, with its own scale and opacity, a tab in the settings (on or off, the sound for a new cube, clickable without focus) and a button in the meter's title bar. Whoever had it shown with the group frame on has the new frame on. [67]

**Digital twins**
- A lookup shows in the twin library's list as soon as it's asked for, above the snapshots, whether started with **Add manually**, from a player's Digital twin tab or for the party: the character and server, their class once the website's profile is in (a second or two after the lookup starts; at once for a player with a snapshot already), and a bar that fills as the website answers the lookup's requests (about 34, one every 0.7 s), outlined to its full length, with the percentage done in the middle. Lookups still waiting for their turn show an empty bar at 0 %. When done, the row gives way to the new snapshot. [67]
- A **Note** column in the twin library: the new pencil beside a snapshot's heart opens a box for its note (Enter or a click elsewhere keeps it, Esc drops it, emptying it removes the note). The list shows each note, in full when you hover it; the notes are kept beside the snapshots (notes.txt in the twin-library folder), and deleting a snapshot deletes its note. The library window is wider for the column. [67]

**Meter**
- The aggro column has a third setting, **Auto**, now the default: shown while your character is a Gladiator or a Templar (the tanks, as in the best runs' aggro), hidden for the other classes, and switching along when you play another character. A click on its row (Settings → DPS meter → Main window metrics) goes through Auto, Show and Hide. From older settings a shown column stays shown, a hidden one becomes Auto. [67]

## 13 Nov 2026 · build 66

**Game data from the Steam client**
- The skill, NPC, map and server names and the boss list now come from the Steam client's own data (upstream Aion2Flow's Steam data, client build 26581260, 12 Nov 2026) instead of the Korean client's. Class skills are the same in both. [66]
- 156 NPCs the old data had as normal monsters are bosses now, so they get their own boss fights, fight graphs and best runs: among them Ashpile Vasma, Abandoned Apostle Shuska, Executioner Vidala, Akula of Chaos, Guardian Lord Nahma and the 32nd Division's officers. The Central Abyss Fusion Reactor in front of Ketu counts as a boss too, as the game marks it. [66]
- New: the bosses of the Abyssal Forge: Ludra raid (Isolation Specialist Rahu, Abyssal Wings Ketu, Eternal Ludra and their reactor), and the raid's map name instead of "Raid Test". 142 monster skills and 14 NPCs carry Steam's names (Prideful Atiel is Atiel, Kabloom is Alluring Dionae), as do three maps (Chaotic Outer Reshanta). [66]
- About 430 NPCs only the Korean data knows stay known, with their old names: Eternal Ludra's summons, which the Steam client spawned in the raid in October, would otherwise have shown up as players in the meter. [66]
- The Chinese interface shows the English game names: the Steam data has none in Chinese. [66]

**Deutsch**
- New language **Deutsch** (Settings → General → Language): the whole overlay in German, with the game's own German names for skills, NPCs, bosses and maps from the Steam client's data (Vollendete Berk, Kromedes Gier, …). The class names follow the German client (Beschwörer, Waldläufer, Magier, …); the meter's short column heads stay as players write them (DPS, Σ DMG, Σ Heal, UHS) with German tooltips. A new install on a German Windows starts in German; existing settings keep their language. [66]

## 13 Nov 2026 · build 65

**Fight graphs**
- **Compare**: the Stored runs tab has a tick box beside each run; tick two to five and click **Compare** to see them in the new Comparison tab: a section per metric with each run's graph one below the other (the first ticked on top), each labelled with the boss, when and how long. Folding a section folds that metric in the Fight graphs tab too, and the other way round. One legend on the right shows or hides You, the party, the ping and, with **Each party member**, every member by name across the runs, in every graph at once. [65]
- The overview's colours read as they mean: healing (HPS) green, damage taken red; missing HP (UHS) is violet, aggro aqua and stagger yellow, damage stays blue. Your deaths are white crosses in the overview now, as red is the damage taken there (in the graphs below they stay red). The set was checked for colour blindness on the frame's dark background. [65]
- For a cleric the overview's UHS is the whole group's missing HP now, as their runs are ranked by it: marked **UHS***, with the note in gold when hovering its legend entry, as in the runs tables. [65]
- **Smooth curves** (beside the frame's other options, and in Settings → Fight graphs): the curves follow an average of the seconds around each (about ±5 s, weighted towards the second itself), so single big hits and heals every few seconds no longer make them spiky; peaks stay where they were, as the average reaches as far back as ahead. Hovering still lists each second's own values. It costs next to nothing: the average is worked out once when a graph changes (at most once a second), and the curves have as many points as before. [65]
- **Equal time scale** (on top of the Comparison tab): a second is as wide in every graph, so the longest run fills the width and the shorter ones end early, and how long a damage spike lasts or how far healing trails damage taken compares directly. Off, each run fills the width. [65]

## 13 Nov 2026 · build 64

**Settings**
- The settings open in a window of their own, with tabs: **General** (language, topmost mode, time format, boss time limit, overhealing, clickable without focus, hotkeys), **Visuals** (every frame's scale and opacity), **Audio** (everything that makes a sound), **DPS meter**, **Group frame**, **Skill monitor**, **Fight graphs**, **Digital twin library** and **System** (packet recording, version, updates). The meter's gear opens it, the group frame's and the fight graphs' gears at their tab. It can be moved and opens where it was last. [64]
- A frame's tab has its switch at the top; while the frame is off, the rest of its settings are faded and can't be changed. The Visuals and Audio tabs fade a frame's rows the same way. The digital twin library's tab doesn't fade: the library opens with lookups off too. [64]
- New: an opacity for the fight graphs, the skill monitor and the digital twin library, and a scale for the library. The skill monitor's scale moved from its list of skills to the Visuals. [64]
- The boss alert (sound, volume, quiet time) is in the Audio tab as well as the group frame's; its volume is the cube finder's too. [64]

**Meter**
- A click on a column's head sorts the meter by that column, the highest first; a second click turns the order round, the lowest first. An arrow beside the head shows the column and the order (▾ highest first, ▴ lowest first), as in the fight graphs' runs tables. It sorts the boss fights' rows too, and it's the same setting as **Settings → DPS meter → Sort by**, which now lists every column, with a new **Sort order** row below it. [64]

**Who you are**
- An overlay started in the middle of a session knows who you are within seconds now. Until now only the game's own-character packet (0x3336) said so, and the game sends it only at login and on a map change, so an overlay started after it had no "you": the group frame left you out and the fight graphs had nothing of yours. A packet the game sends only about your own character (0x4a36, up to 50 a minute in fights) names you now; in 17 recordings it always matched. Until the next map change says otherwise you go by the character the overlay remembers from your last session. [64]

**Fight graphs**
- New **Fight graphs** frame (Settings → **Fight graphs** → On): a boss fight (pull) second by second, the value at 1:40 being what happened between 1:39 and 1:40. It shows the pulls of whatever the meter shows (live, or the history entry picked there), follows the newest pull, and the box at its top picks another one. Like the group frame it can be moved anywhere, has a gear that opens its settings, and lets clicks through while the game has focus. [64]
- A graph per meter column: damage per second on the boss, healing per second (only the HP it restored while overhealing is left out, like the meter), damage taken, unhealed health (missing HP), aggro (how much of each second the boss was after them) and stagger. Each shows you as a teal area, the party's total as a white line and your ping as a grey line on its own scale on the right (ms). With **Each party member** every member gets a line of their own, listed in the legend in its colour. Grave crosses mark when you died, and with **Other members' deaths** when the others did. Clicking an entry on the right hides or shows that line in every graph; clicking a graph's title folds it away. [64]
- Above them the **overview** shows your own metrics together, each scaled to its peak in the fight; the metrics on its right are picked by clicking. With none picked it hides itself, and **Show overview** brings it back. [64]
- Hovering a graph marks that second in all of them and lists the values then, with the skills your part came from. This works while the game has focus too. [64]
- The frame keeps its width, the time axis squeezing as the fight goes on, and its height follows what it shows: folding graphs away or hiding the overview makes it shorter. **Scale** in its settings sizes it (50–200 %, apart from the main UI scale, like the group frame) once the slider is let go. [64]
- **Personal bests**: each boss you kill is compared with your best pulls of it, per character. Only kills the overlay saw from the start count (the boss lost at least 90 % of its HP while it watched). More is better for damage, healing and stagger, less for damage taken and missing HP; for aggro more is better for Templars and Gladiators, less for everyone else. A pull is kept while it's your best in at least one of them, together with its history entry, in the `best-runs` folder next to the settings. [64]
- **Best pull by** in the frame's settings picks the metric for your best pull of the boss shown. In every graph it's drawn as a dotted teal line ("Your best pull" in the legend, hidden by a click like the others), in full even when it lasted longer than the pull shown. [64]
- A pull that beats your best in anything says so in a gold banner at the top of the frame when it ends, with the old value beside the new one. The first complete kill of a boss is kept as its best. [64]
- Your ping goes into the journal now, so history entries and the best pulls keep it. [64]
- The frame has tabs now: **Fight graphs**, **Best runs** and **Stored runs**. **Best runs** lists your best pulls of a dungeon's bosses (or of every dungeon), a column per metric, with the values a pull is your best in marked in gold. **Stored runs** lists the pulls you kept with **Store run** (next to the pull picker on the Fight graphs tab; from a history entry too), together with your bests, tinted gold. Clicking a column head sorts by it, the best first; a second click the other way round. [64]
- **Clerics go by the group's UHS**: unhealed health is a healer's key figure, so a cleric's runs are ranked by the whole group's (everyone's missing HP in the pull, the graphs' Party line), not by their own; every other class by their own. The runs tables mark it "UHS*", the dotted best line in the UHS graph is then the group's, and the banner says "UHS*" too. Runs kept before this have no group figure, so a cleric's next complete kill starts the group bests. [64]
- The column heads of the runs tables say what each column is, as the meter's do, and how the runs have it; for a cleric the UHS* head adds the group note in gold. [64]
- Each run opens its history entry in the meter and its graphs in the frame (the clock button). The trash removes a stored run (it asks once); a best among them stays a best. A stored run counts as a best only when it was a complete kill. [64]
- The tabs stay in the frame while the game has focus. [64]
- **Clickable without focus** (Settings → General, a toggle per frame; also in each frame's tab): a frame that's on takes clicks while the game has focus, one that's off lets the mouse through to the game until the overlay has focus. The digital twin library and the playback window are on, as they always took clicks; the group frame, the fight graphs and the skill monitor are off, as before. The meter keeps its pin button for that. [64]
- After the frame had been dragged, it could stop growing and shrinking with what it shows: the best-pull banner then pushed the last graph out of sight and made the graphs scroll. It grows downwards by the banner's height now, and shrinks back once the next pull starts. The same was fixed for the group frame, the skill monitor, the settings, the digital twin library and the alert sound editor. [64]
- While the game has focus the frame shows only what's in use: the pull box, the open graphs, the curves that are on and the options that are ticked. Folded graphs, curves turned off and the other options come back once the overlay has focus, as only then can they be clicked, and the frame shrinks to the rest. [64]

## 12 Nov 2026 · build 63

**Player details**
- Hovering a skill in the Outgoing and Incoming tabs (damage, healing, shields) shows what it does, like the buffs: for the player's own skills with the numbers at their skill level when their digital twin is known, else as a range from level 1 to max (as for the skills others used on them), and the specializations the skill's code names. [63]

**Digital twins**
- The Skills card (the Digital twin tab and the library) shows each skill's icon, and hovering a skill shows what it does with the numbers at the twin's level of it. [63]
- The comparison's skills have their icons too. Hovering a skill's name shows what it does with the numbers from level 1 to max; hovering a snapshot's level of it shows the numbers at that level. [63]
- Clicking a snapshot in the twin library opens it on a tab of its own, with the same cards as the Digital twin tab: the stats with their parts, base stats, gear, skills, Daevanion and titles. [63]
- New **Comparison** tab in the library: tick two to five snapshots and click **Compare** to see them side by side, a row per stat (level, combat power, gear score, the base stats, the stats from gear, Daevanion and titles, the skill levels, and the nodes open on each Daevanion board) and a column per snapshot. Skill levels are compared among the snapshots of the reference's class; the others show a dash. What the Daevanion nodes give is already in the stats (their "Daevanion" part) and in the skill levels. **Reference** picks the snapshot the others are measured against (the first one ticked, to start with). With **Difference to the reference** the others show how much more (green) or less (red) they have: 64 Dexterity against the reference's 10 reads +54, 10% Attack against 9.9% reads +0.1%; a stat a snapshot doesn't list counts as 0, and hovering a value shows the number itself and the change in percent. **Biggest differences first** sorts each section's stats by how much the others differ from the reference in percent, averaged over them (120, 140 and 80 Attack against 100 make +13.3%); a big drop counts as much as a big gain, and equal ones keep their order. Stats the website gives both as a number and as a percentage ("Attack" and "Attack %") have a row each. Snapshots of the same character show how they changed. [63]
- A click on one of the stats from gear, Daevanion and titles in the comparison (those marked ▸) unfolds where it comes from: a line for each source any of the compared snapshots has it from (each base stat's effect, the titles, each gear slot with its main and sub stats and enchantment, each arcana card by its kind, the magic stones, each Daevanion board), with each snapshot's part. A skill's level unfolds the same way: the levels put in with skill points, each gear slot, each arcana card kind (Chalice, Parchment, Compass, Bell, Mirror) and Daevanion. The sources always come the biggest difference first. With **Difference to the reference** the parts show as more or less than the reference's part. Another click folds it again. [63]
- New **Favourites** tab in the library: the ♥ beside a snapshot's trash button marks it as a favourite (filled) or takes it off again, and the tab lists the favourites with the same buttons. The marks are kept in the library folder. [63]
- The trash button beside **Compare** deletes every ticked snapshot at once, after asking ("Delete 3 entries?"; a second click deletes). Any number of snapshots can be ticked now, Compare takes two to five. On the Favourites tab only favourites stay ticked, so nothing that isn't shown gets compared or deleted. [63]
- Fixed: with snapshots in the twin library the overlay closed right after starting, before showing a window (since build 62, which loads the library at start). [63]

**Group frame**
- Hidden Cube finder: each cube's distance and arrow now sit right of its banner, whatever sides the members' distance and arrow are set to (they took the members' places, so with the members' arrow turned off a cube had none). With the auras on the left the frame is mirrored, and they go left of the banner. [63]
- The cube's arrow is three-dimensional, seen from behind you like the game's camera, and turned to the way you're heading: pointing away from you (up) means the cube is ahead, towards you (down) behind you. It tips up or down as the cube lies above or below you, and keeps its colours (green above, red below, blue level). The game doesn't say which way you or your camera face, so the way you last moved counts: the arrow shows once you've gone a few metres and keeps that way while you stand. Hovering it explains this. [63]
- The party members' arrows are three-dimensional now too, the same as the cube's: turned to the way you're heading and tipped up or down as the member stands above or below you, in the same colours. Like the cube's, they show once you've moved a few metres (the members' arrow has to be on in the frame's settings). [63]

## 11 Nov 2026 · build 62

**Game update of 11 Nov 2026**
- Map changes count again. Since the update the game says "arrived" with a different packet, so after the first map of a session the overlay no longer noticed entering or leaving a dungeon: the group frame kept the old party (everyone twice at the start of a dungeon, players who had left the party), the meter could keep someone from the run before, and runs weren't split by map. [62]
- The group frame now goes only by the newest party list: entering a dungeon the world server's list (with everyone's old ids) can come seconds before the dungeon's, which also showed everyone twice. [62]

**Boss fights**
- Boss fights in the meter and in history entries carry the boss's name: "Boss #1 (Kromede's Desolation)". Bosses the game data doesn't name, such as ones announced before the overlay was started and those in history entries from before build 61, keep the number alone. [62]

**Digital twins**
- New **Digital twin** tab in the player details, next to Buffs: the player as the game's official character website (aion2.plaync.com) shows them. It lists the sums of their stats from gear, Daevanion and titles, each with its parts; their base stats and what those give; every gear item with its stats, magic stones, theostone and the skill levels it adds; all skills with their level (the one the game uses them at, gear and Daevanion included) and how much of it gear and Daevanion add; the Daevanion boards with the nodes opened; and the equipped titles. The class's own base values and buffs aren't on the website, so the sums leave them out. [62]
- **Look up** in the tab asks the website for that player. With the new setting **Digital twins** on, party and force members (and you) are looked up automatically as they show up in the meter. A lookup takes about a minute per player, as the website is asked one thing at a time; each player is looked up once per session, **Look up again** fetches fresh data. Only characters on the global servers (NA, EU, Asia, Latin America). [62]
- History entries show each player's twin as it was looked up around that fight, and exported entries carry the twins along. [62]
- New **Digital twin library** (the people button in the meter's title bar): every twin looked up is kept, also over restarts (in the folder `twin-library` next to the settings), and listed the newest first with the character and server, the class with its icon, the gear score (the website's item level), combat power and when the snapshot was taken. **Add manually** looks up any character: pick the region and server (your own is chosen to start with), type the name, and the twin is added once the lookup is done (about a minute). Each snapshot has a trash button, which asks once ("Delete?") before it deletes. Comparing snapshots comes later. [62]
- The library is there from the start: each player's newest snapshot is loaded when the overlay starts, so the Digital twin tab and the buff numbers at a caster's level work right away; with automatic lookups on, each player still gets one fresh lookup per session. [62]
- New button in the meter's title bar, next to the library (a person with a refresh arrow): looks you up again on the official website, which adds a snapshot of your twin to the library. Its tooltip shows how the lookup goes, and it lights up while one runs. [62]
- The tab also lists the **specializations seen in the fight**: for every skill the player used, which of its five specializations they picked, with what each does (as the game words it, in English). The overlay reads them from the skill ids of what the player did, so they're there without a website lookup too, for the whole dungeon or, opened from a boss fight, for that fight. Active skills show the picks ("3 + 4"); stigmas show how far they're unlocked ("1–3"), the lower ones included (still to be confirmed in game). [62]

**Group frame**
- The overlay remembers your character. Started in the middle of a session it didn't know who you are, as the game only says so at login and on a map change: the group frame stayed empty when you weren't in a group, and the meter had no ⭐ for you. Now it recognizes you as soon as the game names the players in sight (every few seconds), so the frame shows you on your own, with your buffs. The very first start (nothing remembered yet) still needs one map change. [62]
- Hovering a buff or debuff icon now also shows what it does: the skill's tooltip as the game words it (in English), and the caster's specializations where the buff tells them. The numbers are those of the caster's skill level when their digital twin has been looked up (see Digital twins); otherwise, and for stigmas the website lists without a level, they show as a range from level 1 to max ("by 10.5–22.5%"). A boss's debuffs still show only their name. [62]

**Buffs**
- Each buff in the Buffs tab now shows its icon, and hovering it shows what it does, like in the group frame, at the caster's skill level when their digital twin is known. [62]
- Uptime counts buffs kept up by recasting. Recasting a buff that's still on renews it, and the game then names an origin that is no player and the effect by another number, so those stretches were dropped: a Light of Regeneration kept up all fight showed 38 % for its caster instead of 88 %. [62]
- The parts of one buff (the caster's own and the party's, like Light of Protection's or Earth's Blessing's) are one row now. [62]
- Hovering an effect that isn't its skill itself, like Earth's Blessing from Earth Punishment, says whose effect it is and lists the caster's specializations that shape it, instead of the skill's damage (also in the group frame). [62]
- **Hidden Cube finder (experimental)**: the frame lists the Hidden Cubes the game announces around you (from about 170 m), nearest first, each with its distance and direction like a party member, until one is opened. New setting **Hidden Cubes** in the frame's settings: Off, Show (default) or Show with sound (the Blip, at the boss alert's volume, once per new cube). Needs the group frame on. Two cubes recorded in different places had the same code, so it likely knows them all; a cube that doesn't show is worth a recording. [62]

## 11 Nov 2026 · build 61

**Boss fights**
- Bosses have their names again, and only NPCs the game's own data calls bosses start boss fights. Since a game patch at the end of October the game announces every NPC with a different packet; the overlay reads the NPC code from it again, for monsters, bosses, objects and summons alike. Until now bosses were only guessed from their HP, which also turned other NPCs with a lot of HP into "bosses". The guess stays for bosses the game announced before the overlay was started. [61]

**Buffs**
- New **Buffs** tab in the player details, next to Outgoing and Incoming: for the whole dungeon, or, opened from a boss fight, for that fight. It lists the buffs on the player (whose, and for how much of the time they were up) and the player's own buffs, on themselves and on the group. Group uptime looks, moment by moment, at each other group member who is within the group frame's range of the caster or has the buff (a HoT still running on someone who walked off counts), and shows the share of that time they had it. Time dead, or without a known position, counts for nothing. [61]
- For that, the overlay now keeps group members' positions with the history (once a second at most). History entries from before show the buffs and their uptime on each player, but no group uptime. [61]

## 10 Nov 2026 · builds 49–60

**Boss fights**
- After a kill the **Boss** column stays in the live view, with the killed boss's numbers, as the history shows it, until the next boss comes up or you reset. Before, it went away with the boss's HP bar 10 s after the kill, in the table and in the boss fight sections. A boss that is merely out of sight (not killed) still takes the column with it. [60]
- A boss hitting another boss-sized NPC no longer starts a fight for that NPC. It used to show up in the history as a failed attempt although nobody fought it; histories saved before keep that entry. [60]
- The **Boss** column (the share of the boss's HP each player took off) no longer adds up to more than 100 % when a boss gets HP back during the fight: the shares then split the damage the group did to it. [60]

**Group frame**
- Two more built-in boss alert sounds next to the chime: **Knock** (two wooden knocks, "tok-tok") and **Blip** (two soft rising "bloops"). They're listed under the chime in the **Boss alert** sound list; your own sounds follow, up to five as before. [60]
- Buffs/debuffs, the direction arrow and the distance each have their own setting: Left, Right or Off (a click cycles through them). Outwards from the HP bar the order is distance, arrow, buffs; on the left it's mirrored. With the buffs on the left the frame grows to the left, so the HP bars stay in place as buffs come and go. [49, 50]
- Distances no longer vanish 2 s after your last buff, HoT or shield: for up to 10 s they stay, faded, as an estimate (you may have moved since). [50]
- New **Opacity** submenu in the group frame settings (also behind the frame's gear), with a slider each for the HP bars (with shields, names and numbers), buffs/debuffs, direction arrows and distances. 100% is the look so far; lower values fade just that part. [51]
- New **Boss alert** submenu: a sound when the boss turns to you (with the red "Boss is targeting you" banner), off until you turn it on. Pick the built-in chime or a sound of your own: **Add from file…** opens any sound or video file (mp3, m4a, mp4, wav, …), shows its waveform, and you cut out up to 10 s between two edges (with zoom and arrow keys for fine cuts). Your last five sounds are listed, each with an export button to pass it on; whoever gets it adds it the same way. With a volume slider and **Play sound** to try it. [52]
- The boss alert's quiet time (no new alert within it after the last one) is a slider in the **Boss alert** submenu: 0 to 10 s, 5 s as before. At 0 s every switch to you sounds. [53]
- The boss alert's volume goes from 0 to 200 %: above 100 % a quiet sound of your own gets louder (an already loud one starts to distort). [54]
- Boss alert sounds can come from `.ogg` files too, such as Discord's soundboard sounds (Opus inside): Windows has the Opus decoder but can't open Ogg files, so the overlay repacks the sound into a container Windows reads. [59]

**Name**
- The program is now called **Aion2Heal** (`Aion2Heal.exe`). History exports are saved as `.aion2heal` and debug recordings as `.aion2healdebug`; older `.aion2flow` exports can still be imported. [56]
- Its own icon: a green healing cross on a dark teal tile, with a gold heartbeat line at the larger sizes. [57]
- The icon now has gold wings rising behind the green cross (from 48 px up; smaller sizes show the plain cross). The heartbeat version is kept as `assets/Aion2Heal-cross.ico`; `python assets/make_icon.py --style cross` switches back to it. [58]

**Updates**
- Two update settings at the bottom of the settings: **Update automatically** (Off by default; On checks and downloads at every start and installs when you close the overlay) and **Update now** (checks, downloads and restarts into the new version). Updates now come from the healer overlay's own release page, github.com/rassau/AION2HealerOverlay, never from the original Aion2Flow. They show up once the overlay is installed from a release package; a copied folder like today's can't update itself. [55]

## 9 Nov 2026 · builds 39–48

**Group frame**
- Distances follow members who run, glide or blink: their position now updates about every 100 ms instead of every 2 s, so the numbers no longer lag tens of metres behind or jump around. [48]
- The overlay only learns where *you* are when you cast an aura (buffs, HoTs, shields). Distances now hide 2 s after your last one (was 10 s) instead of showing numbers that are 20–50 m off while you move. [48]
- Distance to each member in metres, right of the arrow: green up to 25 m, orange up to 35 m, red up to 40 m, grey past that (out of range). All three marks can be changed in the Group frame settings. [42]
- Arrows, distance and out-of-range dimming now also work for members who are far away. Before, they often had no position. [43]
- Open world: the distance now shows for members who stand still. Members who leave your sight are dimmed, like in the game. [47]
- Hover an HP bar for the real numbers, e.g. "20.580 / 24.212 HP", and what's left of each shield. [44]
- A gear button under the frame opens the Group frame settings directly. [45]
- Death counter per boss fight next to each name (✝ 2), red while dead. It can be hidden ("Deaths per boss fight"). [46]
- The red "boss target" frame now follows the game's own boss frame: it moves when the boss switches target, about 2 s before the first attack, and clears when the boss drops its target. [39]

**Meter**
- Aggro % in boss fights now shows how long the boss was targeting each player. [40]
- Click the meter's title to fold it away. The title and footer stay, and the fold is remembered after a restart. [40, 41]
- With a boss time limit set, the footer shows whether the group's DPS is ahead or behind, e.g. "(+1.34k)" in green or "(−193)" in red, also while folded. [41]
- History: delete single entries, or use "Clear all". [40]
- Much less memory use in long sessions: fights that drop out of the history are no longer kept. [40]

## 8 Nov 2026 · build 38
- Group frame: a red frame around whoever the boss is attacking, and a pulsing "Boss is targeting you" warning when it's you. Only for bosses, never in PvP. [38]

## 6 Nov 2026 · builds 30–37
- A purple frame around the HP bar while that player has a debuff, even with debuff icons hidden. New setting "Buffs without duration" (Show/Hide). [30]
- Shields disappear exactly when they break or run out, and shrink as hits land (oldest shield first; damage over time ignores shields). [31]
- Direction arrow for each member (north up; green = above you, red = below, blue = same level), and the row dims past 40 m. Both hide when a position is older than 10 s. [32]
- Fewer arrow gaps: buffs you cast on yourself now also tell the overlay where you are. [35]
- New settings "Shield bar" (Left/Right) and "Shield animation": each shield is its own segment and blinks in its last 3 s. Any part of a shield beyond the HP is violet. [36]
- Shorter shield text: "(5,15) 20%". [37]
- Builds 33–34 briefly recorded outgoing game data in debug recordings. It was removed again because it's encrypted.

## 5 Nov 2026 · builds 25–29
- **New: Group frame** for healers (Settings → Group frame, off by default). It shows you and your party with HP bars that update faster than the game's party window, debuffs (red frame), and your own buffs and HoTs (gold) with seconds left. [25]
- Its own size slider, "Group frame scale". [26]
- Group frame submenu: Enable, Buffs cast by you, Debuffs, Buffs cast by others (blue frame). [27]
- Hover a buff or debuff icon to see its name. Shields show as a light-blue bar with "5% + 75%". Boss debuffs like Vakron's Gaze no longer show as your own buff. [28]
- Settings → Debugging: record all received game packets to a file, to analyse problems later. [29]

## 3 Nov 2026 · build 24
- "Detailed view opacity" slider for the details window. [24]

## 2 Nov 2026 · builds 17–23
- Detail view: a Stagger column per skill. Clicking a player in a boss fight section shows the details of just that fight. [17]
- Fixed: Benevolence's stamina no longer counts as 1.2M damage. Flat "self-heals" of tank skills (Rush Strike, Infiltrate, …) no longer count as healing. [18]
- Column headings above the table (DPS, Σ DMG, HPS, Σ Heal, Taken, UHS, Aggro, Stagger, Boss), and a tooltip on every value. "Column headings" and "Overhealing" moved directly into Settings. [19, 20]
- "Opacity" slider: 100% is fully solid, 20% barely visible. [21, 22]
- The Boss % column can be switched on and off in Main window metrics. [23]

## 1 Nov 2026 · builds 8–16
- Fixed: your own UHS started late after a zone change. [8]
- The overlay gets wider as you turn on more columns. [9]
- History: export, import and rename entries. [10]
- New Aggro column: each player's share of the boss's aimed attacks and spells. [11]
- Boss section under the boss bar: damage, DPS and aggro on the current boss. An optional "Boss time limit" shows the DPS needed, e.g. "416.6k/s required (316.6k/s missing)". [11]
- Bosses are recognised again after the game update broke it. They show an id instead of a name. [11]
- Every pull is its own boss fight. After a wipe it stays up as a "failed attempt" until the next pull, and earlier fights go into a folded "Boss fights" list that is also saved in the history. [12–14]
- Stagger: a gauge under the boss bar, a Stagger column showing who wore it down, and a stagger count per fight. [15]
- Fixed: nameless "players" that were really summons, and history exports cut off when the overlay was closed. [16]

## 31 Oct 2026 · builds 1–7
- **New:** HPS and total healing columns, which you can also sort by. [1]
- Summons like the Divine Aura turret count towards their owner's damage. [2]
- "Overhealing: Show/Hide": with Hide, only healing that actually restored missing HP counts. [2, 3]
- Healing skills in the detail view get share bars and follow the Overhealing setting. [4]
- New "Damage taken" column. [5]
- New UHS column ("unhealed health seconds": missing HP × seconds). [6]
- Party total UHS in the bottom bar. Your own UHS now works, and heals on summons no longer count as healing. [7]
