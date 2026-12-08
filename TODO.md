# TODO

Ready to work on.  By the time an item is here Pxtl is
confident about it (likely to approve). Each item is one branch.

> **Adding items:** if an item comes from a specific PR, task, or review, note
> where it came from (e.g. "from PR #16 review"). General backlog items need no
> origin.

## Approved Items

The following items are fully approved and can be taken up immediately.

- **Row/Column BoardRenderer Mode**.  Depends on **`RowModelNames` and`ColumnModelNames` and 
  `BoardModelNames` and `MnkeyFog.Text.GameRenderer`**
  - The board does not render the `SpaceDisplayName` on spaces at all. Instead,
    RowDisplayNames are rendered next to the row, and ColumnDisplayNames are
    rendered above the columns. eg (assuming a 4x4 board that is the first of
    several (so the board name is displayed) and has a displayname "U")
    ```
     U┌───┬───┬───┬───┐
      │ A4│ B4│ C4│ D4│
      ├───┼───┼───┼───┤
      │ A3│ B3│ C3│ D3│
      ├───┼───┼───┼───┤
      │ A2│ B2│ C2│ D2│
      ├───┼───┼───┼───┤
      │ A1│ B1│ C1│ D1│
      └───┴───┴───┴───┘
    ```
    becomes (note change in indentation and location of board name)
    ```
    ┌───┬───┬───┬───┬───┐
    │ U │ A │ B │ C │ D │
    ├───┼───┼───┼───┼───┤
    │ 4 │   │   │   │   │
    ├───┼───┼───┼───┼───┤
    │ 3 │   │   │   │   │
    ├───┼───┼───┼───┼───┤
    │ 2 │   │   │   │   │
    ├───┼───┼───┼───┼───┤
    │ 1 │   │   │   │   │
    └───┴───┴───┴───┴───┘
    ```
- **Pass moves**.  In MNKAction, create a new ActionFactory and Action for
  "Pass".  `PassActionFactory` will be a `GameActionFactoryForSimple`.  Full
  `MNKTemplate` will *not* have the `PassActionFactory`, but a new base template
  type `CasualMNKTemplate` will be added. `CasualMNKTemplate` will have the
  `PassActionFactory`.
  - "Pass" is a no-op move for the player.
  - Games being played on templates with multiple actions available will need a
    way to specify which ActionFactory the player is using, both in console
    *and* in Bsky.
  - It may be appropriate to have the `GameTemplate` offer some way to indicate
    the default action, so that `BSky` can assume an action when the player has
    not provided one.
  - `GameActionFactory.Name` shall become a ModelName, with the commandname of
    the existing `MNKAction` be "space". So the command becomes `!play space <x>
    <y>`, or `!play pass` to pass.  The games `KriegspielTicTacToe`,
    `BasicTicTacToe`, and `FreestyleGomoku` shall remain on `MNKTemplate` while
    all other templates shall be on `CasualMNKTemplate`.

- **ModelNamer for Players**.  Player marks are managed by the `ModelNamer`,
  but **not** as `ModelName` objects (unlike boards/rows/columns) — `ModelName`
  doesn't map cleanly here.  Design:
  - A player joins a game (or a game is created with a list of players) carrying
    a **`CommandName`**: the human-typeable name — their BSky handle, or the
    mark char they picked in the CLI.  (BSky: the handle is resolved from the
    player's DID via `Agent.GetProfiles` in the message flow — `HandleNewAsync`
    for the creator, `HandleJoinAsync` for joiners — then set on `PlayerInfo`.)
  - `ModelNamer` holds a list of `string` **PlayerMarks** (not `ModelName`),
    assigned by `playerIndex`.  The PlayerMark is what's drawn on the board.
    In a text message a player displays as
    `$"{player.CommandName}({namer.GetPlayerMark(playerIndex, playersState)})"`.
  - `GetPlayerMark(playerIndex, playersState)` default (no marks provided):
    use the `CommandName` if it is 1 char, else the `playerIndex`.
  - A **numeric 1-char `CommandName` is a user error** — notify the user it's
    not allowed.  Won't arise in BSky (handles are multi-char), possible in CLI.
  - `PlayerInfo`/`Player` expose `CommandName` (`Player` also `Index`).  The mark
    lookup needs the player's `CommandName` by index (via `PlayersState` or a
    full `Player`).  Caching the namer-derived Mark on `Player` is an **open
    question** (very unsure).
  - The existing CommandLine non-typeable-Mark code **stays** (makes a little
    less sense now that there's a built-in mark/name distinction, but the CLI
    generally uses the default mode: each player picks a 1-char Mark — really
    `PlayerInfo.CommandName` — and the namer returns that CommandName as the Mark).

- **Emoji Styling**.  Depends on "ModelNamer for PLayers" & "BoardRenderer
  Constructor" and "Row/Column BoardRenderer Mode". BSky BoardRenderer shall
  take `BoardRendererConfiguration` and namer constructor parameters to produce
  boards that look like this:
  
  Use fullwidth text for rows & space, number-buttons for columns.  Small black
  square for blank spaces, Full black square for lines between spaces if
  gridding and for the Impasse marker.

  ```
  　0️⃣1️⃣2️⃣3️⃣4️⃣5️⃣6️⃣7️⃣8️⃣9️⃣🔟
  Ａ▪️⭕▪️▪️▪️▪️▪️❎▪️▪️▪️
  Ｂ▪️▪️▪️▪️💠▪️▪️▪️🟫▪️▪️
  Ｃ▪️▪️⭐▪️▪️▪️▪️▪️▪️▪️🩷
  Ｄ▪️▪️▪️▪️▪️💧▪️▪️▪️▪️▪️
  Ｅ▪️✴️▪️▪️▪️▪️▪️▪️🔳▪️▪️
  Ｆ▪️▪️▪️▪️🌀▪️▪️▪️▪️▪️▪️
  Ｇ▪️▪️▪️▪️▪️▪️🔘▪️▪️▪️❇️
  Ｈ▪️🛑▪️▪️▪️▪️▪️▪️▪️▪️▪️
  Ｉ▪️▪️▪️▪️🔶▪️▪️▪️🧿▪️▪️
  Ｊ▪️▪️▪️▪️▪️▪️▪️▪️▪️🟣▪️
  Ｋ▪️▪️▪️▪️▪️▪️▪️▪️▪️▪️▪️
  ```

  On further thought, even though the above board only supports 11x11 and the
  circle-surrounded-letter don't *perfectly* line up with emoji buttons, we'll
  go to 15x15. Use the Enclosed Alphanumeric 2-digit numbers for columnIndex
  11-14. They will slightly go out of alignment with the rows below but at only
  4 characters that's probably small-enough deviation in visual alignment.

  List in planned player order:

  　❎⭕💠⭐🔳🔶❇️🌀🟣🩷🛑🟫✴️🔘💧🧿

  Upper limit for size for this mode shall be 11.

- **Bsky Turn Interval** depends on the Pass feature.  Much like we have a
  DefaultAction command name, we need a Timeout Action command name.  For Casual
  MNK games the timeout action will be pass.  For traditional mnk games the
  timeout action will be null, which will be interpreted as "resign".  Timeout
  action must be a simple action, no other types are acceptable.
  - Add a parameter to the create game that is the time interval.  We will use a
    custom C# timespan format where the user supplies a case-insensitive string
    of suffixed numbers, where "w" means weeks, "d" means days, "h" means hours,
    "m" means minutes, "s" means seconds.  EG "1d2h3m" would mean "26 hours and
    3 minutes". This string format will be used both to display the interval and
    to the users where appropriate, and to recieve the interval from the users
    as a parameter when creating a game.  Default value shall be 20 minutes.
    Unparseable values shall be rejected.
  - The Bsky Bot will check all active sessions for games where current time is
    greater than last executed turn time + interval.  To be clear: In round
    robin mode, last executed turn is the turn of the previous player, while in
    synchronous mode it's the last completed *round*.  Modeling it as time
    since start of awaiting current turn to end might be the best approach. If
    the session is awaiting one or more player(s) actions and we have reached
    timeout, those players will be forced to play their timeout action (which is
    resign or pass).
  - Interval data (interval string, last played turn in UTC or Timespan Ago) can
    be included when requesting metadata about the session... do we have a
    function for that besides !board?  Maybe in !list.

- **Add AI player to games in Bsky** (IMPLEMENTED on `bsky-ai-player`, Inc1–4; see MEMORY.md).  Depends on **ModelNamer for Players**
  !addaiplayer command after a game has been created and slots are available.
  AI players do not have a "did" so handling them will be tricky it means that
  Bsky session players are a heterogeneous collection. Their commandnames
  shall be the AI name (the first word of the Description, it may make sense
  to change the AI names to be constructed from multiple poperties, one for
  string Name and one for sbyte Difficutly) but prefixed with "🤖".  If there
  is a name collision (eg adding 2 of the same AI difficulty to a game),
  append or increment a final number suffix to the commandname (starting with
  2) so that if a game has a human player and 3 Randys, they will be named
  Randy, Randy2, and Randy3.  AI players will take their turns as soon as they
  are able with no delay.
    
- **Refactor BoardRenderer Names**, depends on Row/Column BoardRenderer Mode,
  switch term Labeled to Canadian/British spelling "Labelled" Rename
  "RowColumnLabeled" things to "HeaderLabelled".
  
- **Differing Board sizes BoardRenderer support**, depends on "Refactor
  BoardRenderer Names" The game theoretically supports differing board sizes but
  there are no tests proving that it works, and it probably doesn't. Different
  board widths are probably working because they are trivial, but board heights
  are complicated by the line-by-line renderer. Confirm the system supports
  rendering a multi-board game where the boards are different heights, fix
  BoardRenderer to make that happen.  Depends on 
  
- **Drop-based game templates**.  An alternate MNKGame is Drop4, in which
  players do not pick a 2D coordinate but only a *column*.  Marks are placed by
  dropping vertically and taking the lowermost empty space from the top, and a
  column is said to be "full" when the topmost place is taken.  A collision
  happens when two players simultaneously place the same column, which will
  place an impasse mark in the lowermost empty space.
    - This will involve using the column-based action factory, the commandname
      shall be "drop".
    - There are no established rules for Kriegspiel/Fog Drop4, so we will invent
      the rules that
      1. If a full column is blocked, the turn is lost and the topmost space is
          revealed (similar to playing an already-played space in
          KriegspielTicTacToe).
      2. If a piece is played successfully and it is not in the bottom rank, it
          reveals the space *below* it.
    - We will need games:
      - "basic-drop4" is classic round-robin 2-player on a 7-column-wide,
        6-row-high grid.
      - "synchro-drop4" will be up to 4 players on the same size as vanilla
        drop4.
      - "synchro-drop4-large" will be up to 8 players on an 11-column wide, 10
        column high board.
      - "fog-drop4" will be up to 4 players on the same size as vanilla and will
        be kriegspiel + synchro.
      - "fog-drop4-large" will be up to 8 players on an 11-column wide, 10
        column high board and will be kriegspiel + synchro.

## Feasible Items

The following items are not quite ready to start but are generally on the
road-map to-do.

- None.
