# Walkthrough & Checking Guide — Objectives 1 and 2

Use this to play through the **Tutorial** and **Objective 2** start to finish, and to check that the setup works.
Scenes: **testingColliders** (Present) and **testingCollidersPastUpdated** (Past). Start in testingColliders.

> **Spoilers:** the lock codes are listed at the bottom.

---

## 1. Checking the setup in Unity: `Tools > Story > Flag Checker`

| Tab | What it does |
|---|---|
| **Run Check** | Reads every flag and event ID in the ticked scenes, plus the ObjectiveDatabase. Untick scenes you don't care about (e.g. TempTesting). |
| **Problems** | Lists the mistakes that otherwise only show up while playing. Click a line to select that object. |
| **All Flags** | Every flag, with what **sets** it and what **needs** it. Use Search to look one up. |
| **Live (Play mode)** | Shows the flags set so far while playing. You can type a flag and press **Set** to skip ahead (it sets flags only; it doesn't give items). |

Problems it reports:
- **"Nothing ever sets X":** something waits for a flag that is never set, usually a typo. It suggests the closest real flag.
- **A flag with a space at the start or end:** it will never match.
- **"… can never play":** on a StoryInteractable, an earlier event always gets picked first.
- **A StoryInteractable event with no Event ID:** it never plays.
- **A once-only Event ID used on two objects:** finishing one also finishes the other.
- **"Hide When Event Complete" naming an event that doesn't exist.**

Things to know when reading results:
- **Flags are case- and space-sensitive.** `Tutorial-Complete` and `tutorial-complete` are different flags.
- **Objectives set their own completion flag.** `objective1-complete` and `objective2-complete` are set automatically when the objective finishes (straight away once its Finish Flag is set). Each objective now also has a **Finish Flag**, so it ends as soon as its last step happens, even if the player skipped a clue:
  - Tutorial: `tutorial-complete` (opening the reception lockbox)
  - Objective 2: `unlocked-gramophone` (taking the card)
- **Known leftovers:** "Nothing ever sets" errors for `lobby-luggage-1/2/3` (the unused *CheckLuggages* gate) and `entered-warp` (Objective 3, not built yet) are expected for now.

---

## 2. Objective 1: Tutorial ("Inspect Lobby"), Present

| # | Where | Do | Result (flag / item) |
|---|---|---|---|
| 1 | Lobby entrance | Walk in (*Start of Game Dialogue* zone) | `walkin-here`. Task: *Understand Your Situation* |
| 2 | Salvatore (lobby) | Talk With Salvatore | `talk-with-salvatore`. Task: *Check Reception For Hotel Key* |
| 3 | Behind reception | Walk into the *CheckReceptionDialogue* zone | `reception-checked`. Suitcases and reception boxes become inspectable |
| 4 | **Reception Note** | Inspect Note | `reception-note`, item **Reception Note**. *Reception Notes 2–4* appear |
| 5 | Reception Notes 2, 3, 4 | Inspect each | **Mystery Note**, **Unknown Note**, **Rosalia Poster** (Note 4 also sets `unique-scent`) |
| 6 | Tutorial Suitcases 1–4 | Unlock Suitcase (combo lock) | `suitcase1…4-unlocked`. Suitcase 4 gives a **Cigar** |
| 7 | Tutorial Reception Final Lock | Enter the code | `final-lock-unlocked` |
| 8 | Tutorial Reception Lockbox | Inspect | **Hotel Maint. Key**, `tutorial-complete` → **Tutorial done** (`objective1-complete`) |

The stairs unlock at `objective1-complete` (set the moment `tutorial-complete` finishes the tutorial).

---

## 3. Objective 2: "Investigate The Locked Room" (ends with the Ballroom Calling Card)

### Present: Room 145
| # | Where | Do | Result |
|---|---|---|---|
| 1 | Room 145 door | Open Door (needs **Hotel Maint. Key**) | `room145-unlocked` |
| 2 | Step into Room 145 | *startingSecondObjective* zone | `objective-2-start` |
| 3 | Gramophone | Inspect Gramophone (it is broken in the Present) | **Scratched Record**, `gramophone-interacted`, `padlock-puzzle`, `record1-recieved` |
| 4 | Clock | Inspect | `clock-interacted` |
| 5 | Cigar box | Inspect | `cigar-box-interacted` |
| — | (after 3–5) | *Initiate Chronolocket* fires | `chronolocket-active`, `room145-investigated`. **ChronoPads appear** (Lobby, Elevators, Room 145) |
| 6 | Any ChronoPad | Use the Chronolocket | Travel to the **Past** |

### Past
| # | Where | Do | Result |
|---|---|---|---|
| 7 | Eleanor (front desk) | Talk, then **Ask For A Winding Key** | `met-with-eleanor`, **Winding** (to wind the gramophone) |
| 8 | Gramophone | Play **Scratched Record @ 33** | `record1-message`, `record-hunt`, **Memory – Scratched Record** |
| 9 | Clock | Inspect, then **Set the Alarm** to **12:25** | `clock-checked`, then `past-alarm-set` and `clock-solved-in-past` (the **shortcut**) |
| 10 | Couch (BlueRecordLocation, Room 145) | Inspect Cushion | `couch-checked` |
| 11 | *(optional hint)* Salvatore | Talk, then **Room 145 Sofa?** → **More About The Sofa** | `couch-learn-more`, `learned-the-spot` |
| 12 | Couch | **Crawl**, then Reach Under The Couch | **Blue Label Record**, `record3-recieved` |
| 13 | Gramophone | Play **Blue @ 45** and **Blue @ 33** | `record3-message1`, `record3-message2` |
| 14 | Cigar box | Unlock (Lock 1), inspect, then unlock the hidden compartment (Lock 2) | `cigar-box-unlocked1/2`, **Cigar Box Note**, then **Clock Parts** and `cigar-box-complete` |

### Present
| # | Where | Do | Result |
|---|---|---|---|
| 15 | Clock | **If the alarm was set in the Past:** Check the Clock | **Numbered Grid**, `clock-compartment-open` |
| 15b | Clock | **Otherwise:** fix it with **Clock Parts**, then **Set the Time** to **12:25** | `clock-fixed`, then `clock-compartment-open` |
| 16 | Nightstand (needs step 8) | Check Nightstand | **Rose Record**, `record2-recieved` |
| 17 | Puzzle 2 Record 4 Suitcase (needs step 8) | Unlock the suitcase, then inspect | **Amber Records Vinyl**, `record4-recieved` |

### Past
| # | Where | Do | Result |
|---|---|---|---|
| 18 | Gramophone | Play **Amber @ 45** and **Amber @ 130** | `record4-message1`, `record4-message2` |
| 19 | Evelyn (coat room) | Talk, then choose **"Yellow Coat"** (needs step 18) | **Yellow Record**, `record5-recieved` → *Receive all Records* fires (`all-records-received`) |
| 20 | Gramophone | Play **Yellow @ 78** and **Rose @ 130** | `record5-message`, `record2-message` → *All Hidden Messages* fires (`all-hidden-messages`) |

### Present: finish
| # | Where | Do | Result |
|---|---|---|---|
| 21 | Padlock behind the gramophone | Enter the code | `padlock-solved` |
| 22 | Gramophone | Check Compartment | **Ballroom Calling Card**, `unlocked-gramophone` → **Objective 2 done** (`objective2-complete`), which starts Objective 3 (`third-objective`) |

A player who already knows the padlock code can do steps 21–22 any time after step 3. That finishes Objective 2 on purpose.

---

## 4. Answer key

| Lock | Scene | Code |
|---|---|---|
| Tutorial Suitcase Lock 1 | Present | 4632 |
| Tutorial Suitcase Lock 2 | Present | 2860 |
| Tutorial Suitcase Lock 3 | Present | 1234 |
| Tutorial Suitcase Lock 4 | Present | 9753 |
| Tutorial Reception Final Lock | Present | 6767 |
| Puzzle 2 Record 4 Suitcase Lock | Present | 1929 |
| Gramophone padlock (ComboLockPuzzle_Parent 1) | Present | 0589 |
| Cigar Box Lock 1 | Past | 1918 |
| Cigar Box Lock 2 | Past | 1225 |
| Clock (Set the Alarm / Set the Time) | Past / Present | 12:25 |

| Record | Hidden message speed(s) |
|---|---|
| Scratched Record | 33 |
| Rose Record | 130 |
| Blue Label Record | 45, 33 |
| Amber Records Vinyl | 45, 130 |
| Yellow Record | 78 |

---

## 5. Reporting a bug

When something won't unlock:
1. Open **Flag Checker → Live** and note which flags are set.
2. Find the step above that should have worked, and check its required flag in **All Flags**.
3. In your report, include the missing flag and the object's name.
