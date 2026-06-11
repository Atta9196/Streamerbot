# 🎮 TESTING GUIDE — Economy Bot ⚡

> This document lists **all the commands** for the economy bot and the expected response messages you should see in chat. Use this to verify that each action works correctly.
>
> **How to test:** Type the command in your Twitch chat and compare the output with the "Expected Result" below.

---

## 🔧 Prerequisites

1. Streamer.bot is running with the new version of `actions.json` loaded.
2. You are connected to Twitch (or using Streamer.bot's test mode).
3. The `economy.db` database exists in `C:\StreamerBot\Data\`.
4. Check the logs in `C:\StreamerBot\Data\Logs\economy_YYYYMMDD.log` for debugging.

---

## 📋 Test #1: Balance

| | Details |
|---|---|
| **Command:** | `!balance` or `!points` |
| **Who can use it:** | All users |
| **Expected Result:** | `@YourName 💰 0 Fulmini | Grado: Wood | Scommessa Max: 25 Fulmini` |
| **Notes:** | The values change based on your actual points and rank. A new user will see 0 Fulmini, Wood rank. |
| **Template used:** | `MSG_BALANCE` |

### Verification:
- [ ] The message appears in chat.
- [ ] The username is correct with an @.
- [ ] The points (Fulmini) match your points in the DB.
- [ ] The rank is correct relative to the thresholds.

---

## 📋 Test #2: Watch Time (Automatic Points)

| | Details |
|---|---|
| **Trigger:** | Automatic timer (e.g., every 1 minute) |
| **Who gets rewarded:** | ONLY users currently active in chat (Twitch Chatters) |
| **Expected Result:** | No chat message, but the log will show: `Awarded 1pt to X/Y active viewers.` |
| **How to verify:** | 1. Open the log. 2. Search for "WatchTime". 3. Verify that the number of rewarded users equals the number of active viewers. |

### Verification:
- [ ] The log shows "Active viewers detected: N" (N = viewers in chat).
- [ ] The log shows "Awarded 1pt to N/N active viewers".
- [ ] OFFLINE users **do not** receive points (check the DB).
- [ ] Do a `!balance` before and after the timer ticks to confirm +1 point.

---

## 📋 Test #3: Open Bet

### Test 3a — Correct usage
| | Details |
|---|---|
| **Command:** | `!openbet Will we win? | Yes | No` |
| **Who can use it:** | Broadcaster only |
| **Expected Result:** | `🎲 Sfida APERTA! #1: "Will we win?" — [A] Yes | [B] No — !sfida a/b <fulmini>` |
| **Template used:** | `MSG_BET_OPENED` |

### Test 3b — Incorrect usage (missing arguments)
| | Details |
|---|---|
| **Command:** | `!openbet` |
| **Expected Result:** | `Uso: !sfida <titolo> | <opzioneA> | <opzioneB>` |
| **Template used:** | `MSG_OPENBET_USAGE` |

### Test 3c — Bet already active
| | Details |
|---|---|
| **Command:** | `!openbet Test | A | B` (while another bet is open) |
| **Expected Result:** | `❌ C'è già una sfida attiva. Risolvila prima.` |
| **Template used:** | `MSG_BET_ALREADY_ACTIVE` |

### Verification:
- [ ] The bet is created in the DB (`active_bets` table, status='open').
- [ ] The bet_id in the message matches the DB.
- [ ] Opening a second bet simultaneously is blocked.

---

## 📋 Test #4: Place Bet

### Test 4a — Valid bet
| | Details |
|---|---|
| **Command:** | `!bet a 10` |
| **Expected Result:** | `@YourName ✅ Scommessa piazzata! 10 Fulmini su [Yes]. Saldo: 40 Fulmini.` |
| **Template used:** | `MSG_PLACEBET_OK` |

### Test 4b — Invalid choice
| | Details |
|---|---|
| **Command:** | `!bet c 10` |
| **Expected Result:** | `@YourName Scegli [a] o [b].` |
| **Template used:** | `MSG_PLACEBET_CHOOSE` |

### Test 4c — Invalid amount
| | Details |
|---|---|
| **Command:** | `!bet a abc` |
| **Expected Result:** | `@YourName L'importo deve essere un numero positivo.` |
| **Template used:** | `MSG_PLACEBET_POSITIVE` |

### Test 4d — No open bet
| | Details |
|---|---|
| **Command:** | `!bet a 10` (with no active bet) |
| **Expected Result:** | `@YourName Nessuna sfida aperta al momento.` |
| **Template used:** | `MSG_PLACEBET_NO_BET` |

### Test 4e — Bet exceeds max for rank
| | Details |
|---|---|
| **Command:** | `!bet a 999` (with Wood rank, max=25) |
| **Expected Result:** | `@YourName Scommessa max per grado Wood: 25 Fulmini.` |
| **Template used:** | `MSG_PLACEBET_MAX_BET` |

### Test 4f — Insufficient points
| | Details |
|---|---|
| **Command:** | `!bet a 20` (when you only have 5 Fulmini) |
| **Expected Result:** | `@YourName Non hai abbastanza Fulmini! ⚡ (hai 5)` |
| **Template used:** | `MSG_PLACEBET_NO_POINTS` |

### Test 4g — Double betting
| | Details |
|---|---|
| **Command:** | `!bet a 10` (if already bet in this round) |
| **Expected Result:** | `@YourName Hai già una scommessa attiva in questo turno.` |
| **Template used:** | `MSG_PLACEBET_DOUBLE` |

### Verification:
- [ ] Points are deducted immediately.
- [ ] The entry appears in `bet_entries`.
- [ ] The displayed balance is correct.
- [ ] Rank betting limits work correctly.

---

## 📋 Test #5: Lock Bet

### Test 5a — Successful lock
| | Details |
|---|---|
| **Command:** | `!lockbet` |
| **Who can use it:** | Broadcaster only |
| **Expected Result:** | `🔒 Sfida BLOCCATA — niente più scommesse!` |
| **Template used:** | `MSG_LOCKBET_OK` |

### Test 5b — No bet to lock
| | Details |
|---|---|
| **Command:** | `!lockbet` (with no open bets) |
| **Expected Result:** | `❌ Nessuna sfida aperta da bloccare.` |
| **Template used:** | `MSG_LOCKBET_NONE` |

### Verification:
- [ ] The status in the DB changes to 'locked'.
- [ ] After locking, `!bet a 10` no longer works.

---

## 📋 Test #6: Resolve Bet

### Test 6a — Successful resolution
| | Details |
|---|---|
| **Command:** | `!resolvebet a` |
| **Who can use it:** | Broadcaster only |
| **Expected Result:** | `✅ Sfida risolta! [Yes] vince! 2 vincitori pagati a 2x. GG!` |
| **Template used:** | `MSG_RESOLVE_OK` |

### Test 6b — Incorrect usage
| | Details |
|---|---|
| **Command:** | `!resolvebet` |
| **Expected Result:** | `Uso: !risolvisfida <a\|b>` |
| **Template used:** | `MSG_RESOLVE_USAGE` |

### Test 6c — No active bet
| | Details |
|---|---|
| **Command:** | `!resolvebet a` (no active bet) |
| **Expected Result:** | `❌ Nessuna sfida attiva da risolvere.` |
| **Template used:** | `MSG_RESOLVE_NO_BET` |

### Verification:
- [ ] Winners receive 2x the points they bet.
- [ ] Losers receive nothing (points were already deducted when betting).
- [ ] Ranks are recalculated for all participants.
- [ ] The WebSocket overlay receives the `bet_resolved` event.

---

## 📋 Test #7: Annuncio

### Test 7a — Successful announcement
| | Details |
|---|---|
| **Command:** | `!annuncio Hello everyone!` |
| **Who can use it:** | All users (costs 150 Fulmini) |
| **Expected Result:** | `@YourName 📢 Annuncio inviato! (-150 Fulmini, saldo: 350)` |
| **Template used:** | `MSG_ANNUNCIO_OK` |

### Test 7b — Insufficient points
| | Details |
|---|---|
| **Command:** | `!annuncio Test` (with fewer than 150 Fulmini) |
| **Expected Result:** | `@YourName Servono 150 Fulmini per !annuncio (ne hai 42).` |
| **Template used:** | `MSG_ANNUNCIO_NO_PTS` |

### Test 7c — Empty message
| | Details |
|---|---|
| **Command:** | `!annuncio` |
| **Expected Result:** | `@YourName Uso: !annuncio <il tuo messaggio>` |
| **Template used:** | `MSG_ANNUNCIO_USAGE` |

### Verification:
- [ ] 150 Fulmini are deducted.
- [ ] The WebSocket overlay receives the `annuncio` event.
- [ ] The displayed balance is correct.

---

## 📋 Test #8: Season Reset

| | Details |
|---|---|
| **Command:** | `!seasonreset` |
| **Who can use it:** | Broadcaster only |
| **Expected Result:** | `🔄 RESET STAGIONE completato! Stagione 2 iniziata. Statistiche lifetime preservate. GL HF! 🎮` |
| **Template used:** | `MSG_SEASON_RESET` |

### Verification:
- [ ] A new season is created in the DB.
- [ ] All seasonal points are reset to zero.
- [ ] Lifetime points are NOT touched.
- [ ] The overlay receives the `season_reset` event.

---

## 📋 Test #9: Eternal Check (Automatic)

| | Details |
|---|---|
| **Trigger:** | Automatic timer (every 15 minutes) |
| **Expected Result:** | No message in chat. Check the log for "GRANTED Eternal" or "REVOKED Eternal". |

### Verification:
- [ ] Users with ≥35000 points in the top 3 receive rank_id=9.
- [ ] Users who fall out of the top 3 return to their calculated rank.

---

## 📋 Test #10: Chat Payload (Automatic)

| | Details |
|---|---|
| **Trigger:** | Every chat message |
| **Expected Result:** | No visible message. The overlay receives rank, color, icon, and points via WebSocket. |

### Verification:
- [ ] The overlay shows the correct rank and color.
- [ ] `lifetime_peak_rank_id` is updated if the current rank is higher.

---

## 🔑 Command Summary Table

| Command | Who | Action |
|---|---|---|
| `!balance` / `!points` | All Users | Shows balance, rank, and max bet |
| `!bet a/b <amount>` | All Users | Places a bet |
| `!annuncio <msg>` | All Users | Sends an overlay announcement (150 Fulmini) |
| `!openbet <title> \| <A> \| <B>` | Broadcaster | Opens a bet |
| `!lockbet` | Broadcaster | Locks bets |
| `!resolvebet a/b` | Broadcaster | Resolves the bet |
| `!seasonreset` | Broadcaster | Seasonal reset |

---

## ⚡ Ranks Table

| Rank | Point Threshold | Max Bet | Color |
|---|---|---|---|
| Wood | 0 | 25 | #8B6914 |
| Bronze | 500 | 50 | #CD7F32 |
| Silver | 1500 | 100 | #C0C0C0 |
| Gold | 3500 | 200 | #FFD700 |
| Platinum | 7000 | 400 | #00E5FF |
| Emerald | 12000 | 800 | #00E676 |
| Diamond | 20000 | 1500 | #40C4FF |
| Master | 35000 | 3000 | #CE93D8 |
| Grandmaster | 60000 | 5000 | #FF6D00 |
| Eternal | Top 3 (≥35000) | 10000 | #FFFFFF |
