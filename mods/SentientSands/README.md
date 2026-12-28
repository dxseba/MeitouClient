# Sentient Sands Rebirth

Port of the in-game side of *Sentient Sands Rebirth* (Workshop 3819590113), from its DLL (`SentientSands.dll`, Ghidra decompile: strings and
the request builders) and its server's Python sources (read as text; tests run a scratch copy with a scripted model). The original is a
required item. Enable SentientSandsRebirth.mod and this port. Trust both sources before enabling code.

- On entering the game, **Start local server** runs the original server at http://127.0.0.1:5000/ and closes that child when Meitou exits. An existing listener or a custom address skips launch. Disable this option for a separately managed server.
- **Open setup in browser** opens the dashboard on the first run without an LLM configuration. Choose a provider there. Reopen the URL manually for later changes.
- Windows uses the original bundled Python and named pipe. Linux and macOS need python3 on PATH. The adapter uses the .NET Unix socket and can load Flask and Requests from the original's bundled libraries. Stop any manually launched Windows-only main.py before starting Meitou.
- **Windows manual startup** from this Workshop folder uses `python companion.py`. If Python reports missing Requests, use the bundled interpreter with `..\3819590113\server\python\python.exe companion.py`. Running the original main.py directly bypasses the adapter.
- For manual Unix startup run `python3 /path/to/companion.py /path/to/SentientSandsRebirth/server` with the same temporary directory as the game. Check the client log and original server logs if startup fails. Keep port 5000 available.
- **Observed** on Windows at 1280×720 with Meitou 0.37.0. The local server started, responded and stopped with the game. A manually sent NPC line appeared above the character. On Ubuntu under WSL the server responded and emitted settings through a Unix socket. **Unknown** native macOS and Linux gameplay and live provider replies.

- **Chat** (`\`): the original's window (its place, size, rows and game skins) on the character under the pointer (an NPC or a squad mate)
  within 300 of your selected character, else on the NPC nearest it. It shows the thread already open with the target (its title in gold, its
  lines word-wrapped, newest last) and only that conversation's lines. The speaker button cycles your characters near the target; the target
  button the characters near the speaker, then Anyone (the line goes to everyone near and the server picks who answers); Talk, Yell and
  Whisper set how far a line carries; Trigger Radiant closes the window and starts a radiant talk now. Enter or Send posts the line to
  `/chat`; the replies come back as speech bubbles and in the window. While you talk an NPC holds
  a follow order on your speaker (row 31, the player's Follow), which wins over its AI; closing the chat replaces it with a move to where it
  stands, unless an action has given it another order. Squad mates are not held. The order is saved with the NPC: a save made mid-chat
  keeps it following after a load until it is ordered otherwise.
- **Deals**: a line marked `!` starts the server's action dialogue (`!b` barter, `!t` threaten, `!h` heal, `!l` liberate, `!r` recruit,
  `!f` follow, `!d` dismiss, `!q` quest, `! text` lets the server pick, `!e` ends it); its replies show `[BARTER]` and the like.
- **Barter table** (Barter in the window): click the NPC's goods (a trader's whole shop stock, scrolled) and yours onto the table, set cats
  both ways; every line then carries the table and goes as a `!b` line ("How about this deal?" when empty), and an agreed deal opens the
  **offer popup** (Accept checks each side still holds its part, Decline keeps talking).
- **Trade** opens the game's trade window with the NPC.
- **Actions** of the replies and deals: `JOIN_PARTY` (with its fee), `RELEASE_PRISONER`, `HIRE`, `END_HIRE`, `EXPIRE_HIRE`, `GIVE_CATS`,
  `TAKE_CATS`, `ADD_CATS`, `GIVE_ITEM`, `SELL_ITEM`, `TAKE_ITEM`, `BUY_ITEM`, `SPAWN_ITEM`, `RAISE_RELATION`, `ATTACK`, `FIRST_AID`,
  `TRAVEL_TO_TARGET_TOWN(_FAST)`, `RAID_TOWN`.
- **SSR hub** (Ctrl+Shift+F8; the original's F8 takes screenshots in Meitou): Characters (the Dialogue Library: profile, conversation log, favourites, bio), Journal (pages, search, new, edit, save,
  delete), Quests (open and done jobs, abandon), Events (event text, rumour editor: edit, generate, keep, delete; add and delete events) and
  Server (the dashboard's address).
- **Radiant talks**: every 10 minutes of unpaused play the lead and up to four of your characters nearest it within the talk radius (when at
  least three stand together) and the NPCs near them are sent to `/radiant`, never an animal or a downed character; the server picks who
  talks and plays the lines as bubbles.
- **Reports**: every request carries the game events (your faction's attacks; knockouts, wake-ups, deaths and imprisonments near you), the towns
  an override changed and your outposts; the server's `REPORT:` asks for one; renames of your characters go to `/squad_rename`.

## Facts

- **Observed** in the companion’s `chat/chat_prompt.py` and `chat/routes.py`. Thread lines can start with `[Day …]` and mode labels. Direct reply recovery matches the latest player message before showing a missed bubble.
- **Verified** (server `core/pipe.py`, `chat/routes.py`, `chat/offers.py`): one pipe message per connection to `\\.\pipe\SentientSands`, which
  the plugin serves; prefixes `NPC_SAY:`, `NPC_THINK:`, `PLAYER_SAY:`, `NPC_ACTION:`, `NOTIFY:`, `SET_CONFIG:`, `REPORT:`, `APPLY_TRANSLATION:`,
  else `CMD:`. A label is `Name|key`, optionally `>holder key`; actions `[ACTION: NAME: args]`, items as `name: count`. The offer command is
  `CMD: OFFER: ` then id, keys, name, text, `CHECK:`, `RESTOCK:`, `BOX:` and `DEAL:` lines; `/offer` takes `id`, `answer` (accept, decline,
  failed, show), `npc` and the game time. The barter window sends `barter: {squad, deal: {give, take, give_cats, take_cats}}`.
- **Verified** (server `core/routes.py`): the hub's routes and their JSON (`/characters`, `/history`, `/favorite`, `/read_bio`, `/journal*`,
  `/quests*`, `/events*`, rumours); writes send back the listing's `campaign`. `/report` and every request take `events`, `changed_towns`,
  `unique_states`, `player_towns`; events are `attack` (target, attacker), `knockout` / `up` (id, party), `death` / `imprisonment` (party),
  with `day`, `hour`, `minute` (`core/world_events.py`).
- **Verified** (decompile): `/radiant` is `{"participants", "npcs", "player_context", "events", "changed_towns", "unique_states",
  "player_towns"}`; `SET_CONFIG` keys `g_enableRadiant`, `g_radiantIntervalSeconds`, `g_proximityRadius`; `RAID_TOWN` and
  `TRAVEL_TO_TARGET_TOWN` give the NPC AI task 18 and 53 toward the named town. Server defaults: radiant on, 10 minutes, talk radius 150.
- **Verified** (server `chat/characters.py`, `core/game.py`): the server keys every profile, memory and log by `npc_id`, so a character
  whose `npc_id` changes gets a new profile. The port's key is `L` and the character's lasting id (`world.LastingIds`, given to every
  character the facts read), kept across saves, loads and an NPC platoon being remade; the first port keyed by `slot.generation`, which a
  load or a respawn changes (player report: several bios of one character). Profiles made under the old keys stay in the campaign.
  An import starts with no lasting ids (Meitou `docs/modding.md` "Character ids"), so its characters got new keys and new provisional profiles
  beside the old ones until 2026-12-08 (player report). Now an import reads the save's `meitou-mods/character-ids.json` and gives each
  character it brought (same save handle and record) its old key as the port's character tag, which the new game's saves keep.
- **Verified** (decompile: the plugin's `npc_id` writer and its `rekey` event; server `core/world_events.py`, `store/campaign_db.py`
  `rekey`): the original's `npc_id` is `u:` and the record's string id for a unique character, else `h:` and the character's handle as
  index-serial-container-serial of its platoon; at a squad change it reports `rekey` (old, new) and the server moves the records.
- **Verified** (decompile: the `JOIN_PARTY` handler): with a fee, the player must hold it, else the NPC does not join; it is paid; a hire
  contract on the NPC's blackboard ends; the game's own recruit (`PlayerInterface::recruit`, which asks for no dialogue line) takes the NPC; a
  slave among the recruits is a slave no more; it posts "<name> joined your squad.". The port refuses a dead NPC and the faction's head cap
  (the game's recruit says "It looks like your squad is a little full.", Meitou `docs/game/dialogue.md` "Recruiting"). Until 2026-12-08 it
  also asked for a dialogue line that recruits, so most NPCs said they "have no dialogue that makes them join" (player report).
- **Verified** (server `core/game.py` `is_player_faction`, `chat/prompts.py`): the server takes the player's faction from the lead's
  `faction` and matches squad members by that name or `factionID`. The port sends the player's rename there (the data's name is Nameless).
- **Verified** (decompile: the plugin's three character writers put `animal`, true or false, after `race`; server `chat/characters.py`
  `animal_flag`, `chat/chat_prompt.py`, `chat/action_dialogue.py`): an animal's profile is an animal's (animal names and personalities, no
  backstory), it never overhears a chat, and it makes no deals; a Fishman counts as one too. The port sends the engine's animal test
  (`SquadRegistry.IsAnimal`); until 2026-12-04 it sent no `animal`, so every animal, a squad's pack animals included, was a person
  (player report).
- **Verified** (decompile: the radiant request's two collectors; server `chat/routes.py` `radiant_conversation`, which never reads
  `animal`): neither radiant list takes a dead character, one failing a second state test (the port: downed), or an animal (the test the
  `animal` field writes). `participants` is the selected character (else another that passes), then the player's characters nearest it
  within `g_proximityRadius`, at most five; with fewer than three it is sent empty, and with no NPC either nothing is sent. The port sent
  every character near the lead from one up, animals included, until 2026-12-04, so a squad's dog spoke lines in radiant talks (player
  report) and a lone character talked to itself.
- **Verified** (decompile: the chat window's builder and its MyGUI calls; server `chat/routes.py` `/chat_thread`, `/chat` `mode` and
  `anyone`): a `Kenshi_WindowCX` window at 18.75 % and 21.5 % of the screen, 62.5 % wide and 36.5 % high: the thread's title in gold, the
  history (a read-only edit box), a row of speaker, Barter, "Message for" and target, the text box, and a row of Talk, Yell, Whisper, Send,
  Cancel and Trigger Radiant; the target list ends with Anyone. `/chat_thread` (`npc_id`, `anyone`) gives the open thread's `title` and
  `lines`; a line to Anyone names the speaker as its target. Until 2026-12-04 the port drew a flat box of one-line labels holding every
  shown line, radiant talks included, with no speaker, target or mode.
- **Verified** (server `chat/offers.py` `goods`, `sells_stock`, `_acts`; decompile: the context writes `stock` with the item writer of
  `inventory`): an NPC whose context has `stock` and that trades sells and buys only that stock (`SELL_ITEM` / `BUY_ITEM`), else what it
  carries (`GIVE_ITEM` / `TAKE_ITEM`); a deal tag naming goods the NPC lacks is dropped ("made an offer it can't keep"). The port sends the
  goods of an NPC's squad shop as `stock`; the first port sent none, so a shopkeeper offered only what it carried (player report: `[BARTER]`
  replies with no deal).
- **Observed** in the companion’s `chat/chat_prompt.py` and `chat/routes.py`. Thread lines can start with `[Day …]` and mode labels. Direct reply recovery matches the latest player message before showing a missed bubble.
- **Verified** (server `core/pipe.py`, `chat/routes.py` `answer_offer`; decompile: `{"answer": "show"}` to `/offer` on a send): the server
  drops a pipe message no pipe instance takes within 0.25 s; the `/chat` answer's `offer` says a popup is due, and `/offer` `show` sends it
  again (or `CMD: OFFER_GONE`). The original asks when the player sends a line while the popup is missing.
- **Verified** (decompile; server `chat/routes.py`): the barter window sends `!b ` and its text, "How about this deal?" when empty; an
  unmarked line is plain chat, and the server makes a deal of the table only for a `BARTER` line.
- **Verified** (decompile: the plugin's hook on `PlayerInterface::update` drains the pipe's messages every frame, before its one pause check,
  which stops only the radiant clock): the original shows lines and runs actions while the game is paused. The port's chat commands are
  paused commands (`IPausedCommand`, docs/modding.md "Commands while paused"); before, they waited for the next tick, so a deal accepted
  while paused moved nothing until the game ran (player report: `[BARTER]` replies, no transaction).
- **Observed** (a scratch copy of the real server, its model a script; a new game on the 0.26.3 nightly at 1280x960, a squad of Mu, two
  Dust Bandits and a Bonedog): the radiant talk took the three people, not the dog; a chat with a wild Skimmer went out with the animal
  prompt; the chat window showed the thread's title and timestamped lines, wrapped long replies, cycled the target to Anyone and the speaker
  past the dog, and rose above the squad bar with the barter table open. The overlay draws a skin, not a template (`Kenshi_WindowCX`,
  `Kenshi_Button1` and `Kenshi_EditBox` drew nothing), so the window is built from their skins.
- **Observed** (a shop at The Hub): item names hold colons and brackets (`The Pacifier: Guidance For A Troublemaker`,
  `Bolts [Regulars]`), so an action's count is after its last colon and the action ends at its last `]`.
- **Unknown**: whether a canon profile reaches a unique: the port sends `h:` with its own key, never the original's `u:`, so only the
  server's `adopt_canon` (by `template_id`) can map one. Profiles made by the original game (its `h:` handle keys) do not carry over to the
  port. The `squad_jobs` of a context (the AI tasks of the squad's package) are not sent, so the server cannot tell a bar crowd and NPC-only
  radiant talks rarely start. `unique_states` is sent as none.

## Port

- No Harmony patches: every gap closed through existing APIs or reflection on Meitou's internals: `Meitou.Simulation.Trading.OpenTradeNow`
  (DA_TRADE's command), `Meitou.Simulation.Dialogue.DialogueSystem.JoinPlayer`.
- Travel and raids: `world.GiveOrder` with task 53 / 18 and the town when the game takes it as an order; else the NPC's platoon is held and sent
  there (`PopulationSystem.HoldPlatoon`, `SendPlatoon`) and the NPC walks there. First aid: `FirstAidOrder` on the player's character. Hire:
  `StartContract` (the hire package setting, Bodyguard by default). Release: the cage unlocks (`FixtureRegistry.SetLocked`), `GetOutOrder`,
  `FixtureRegistry.FreeSlave`.
- A recruit leaves its squad, so a hire of that squad no longer holds it; the port ends no contract.
- Items move between inventories by shown name; a shop's goods (a building shop's stock containers, a squad shop's stock grid, without money
  items) for `SELL_ITEM` / `BUY_ITEM`; a deal that moves fewer than it names says so on screen. `SPAWN_ITEM` makes the record of that name.
- A due popup is also asked for (`show`) on its own after 10 s without a server message (port's choice).
- The chat window stays open after Send and its box takes the keys again (the original closes it); Trade sits in the speaker row (port's
  choice).
- Events come from `ICharacterDeathObserver`, `ICombatHitObserver` (one attack per pair and game hour) and a look every second at the
  characters near the lead; nothing they keep enters the world's state.

## Missing

Nothing that needs an engine change. Not ported: the hub's settings page (the server's own dashboard does it), the cheat window, and the
original's UI translation (`APPLY_TRANSLATION`; the port's texts go through the game's lookup). **Observed** (a scratch copy of the real
server, its model a script that agrees; a new game on the 0.25.1 nightly, a shop at The Hub with 28 goods): a `!b` chat line and a barter
table deal each opened the popup, and Accept took 50 cats and moved a Water Jug out of the shop's containers, running and paused; a stand-in
server that held the popup back got it on the `show` ask. **Unknown**: real models' replies (a malformed deal tag is the server's to drop).
