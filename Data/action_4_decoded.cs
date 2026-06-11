

// ─────────────────────────────────────────────────────────────────────────────
//  SHARED HELPERS  ◄── paste this block at the top of EVERY action
// ─────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Data;
using System.Data.SQLite;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// ── Configuration ─────────────────────────────────────────────────────────────
public static class EconomyConfig
{
    // ★ Adjust paths here if you move the database or log folder
    public const string DB_PATH  = @"C:\StreamerBot\Data\economy.db";
    public const string LOG_DIR  = @"C:\StreamerBot\Data\Logs";
    public const string ICON_DIR = @"C:\StreamerBot\Data\icons";   // local overlay path

    // Connection string — pooling keeps connections warm without leaking handles
    public static string ConnStr =>
        $"Data Source={DB_PATH};Version=3;Pooling=True;Max Pool Size=5;" +
        "Journal Mode=WAL;Synchronous=Normal;";

    // ★ Economy constants — adjust here centrally
    public const int WATCH_TIME_POINTS = 1;        // pts per minute
    public const int ANNUNCIO_COST     = 150;      // pts deducted by !annuncio
    public const int BET_PAYOUT_MULT   = 2;        // winner multiplier (2.0x)
    public const int ETERNAL_MIN_PTS   = 35000;    // floor to qualify for Eternal
    public const int ETERNAL_TOP_N     = 3;        // top N positions get Eternal

    // ★ Rank thresholds — index 0=Wood … 8=Grandmaster (9=Eternal is dynamic)
    public static readonly int[] RankThresholds = { 0, 500, 1500, 3500, 7000, 12000, 20000, 35000, 60000 };
    public static readonly string[] RankNames    = { "Wood","Bronze","Silver","Gold","Platinum","Emerald","Diamond","Master","Grandmaster","Eternal" };

    // ★ Max bet per rank (index-aligned with RankNames)
    public static readonly int[] MaxBets = { 25, 50, 100, 200, 400, 800, 1500, 3000, 5000, 10000 };

    // ★ Rank colours for overlay Legacy Aura
    public static readonly string[] RankColors = {
        "#8B6914", // Wood
        "#CD7F32", // Bronze
        "#C0C0C0", // Silver
        "#FFD700", // Gold
        "#00E5FF", // Platinum
        "#00E676", // Emerald
        "#40C4FF", // Diamond
        "#CE93D8", // Master
        "#FF6D00", // Grandmaster
        "#FFFFFF"  // Eternal
    };

    // WebSocket server address (Streamer.bot built-in WS server)
    public const string WS_BROADCAST = "ws://127.0.0.1:8080/";
}

// ── Logger ────────────────────────────────────────────────────────────────────
public static class EconomyLogger
{
    private static readonly object _fileLock = new object();
    private static string _file;
    public  static string InitError { get; private set; }

    static EconomyLogger()
    {
        try
        {
            if (!Directory.Exists(EconomyConfig.LOG_DIR))
                Directory.CreateDirectory(EconomyConfig.LOG_DIR);

            _file = Path.Combine(
                EconomyConfig.LOG_DIR,
                $"economy_{DateTime.Now:yyyyMMdd}.log");

            // Append startup line; creates file if not exists
            Append($"[{DateTime.Now:HH:mm:ss}] [SYSTEM] [----] Economy logger initialised. DB={EconomyConfig.DB_PATH}");
        }
        catch (Exception ex) { InitError = ex.Message; }
    }

    public static void Info (string comp, string msg, string tid) => Append(Format("INFO ", comp, msg, tid));
    public static void Debug(string comp, string msg, string tid) => Append(Format("DEBUG", comp, msg, tid));
    public static void Warn (string comp, string msg, string tid) => Append(Format("WARN ", comp, msg, tid));
    public static void Error(string comp, string msg, Exception ex, string tid)
        => Append(Format("ERROR", comp, $"{msg} | {ex?.GetType().Name}: {ex?.Message}\n  {ex?.StackTrace}", tid));
    public static void Fatal(string comp, string msg, Exception ex, string tid)
        => Append(Format("FATAL", comp, $"{msg} | {ex?.GetType().Name}: {ex?.Message}\n  {ex?.StackTrace}", tid));

    private static string Format(string lvl, string comp, string msg, string tid)
        => $"[{DateTime.Now:HH:mm:ss.fff}] [{lvl}] [{comp,-14}] [{tid}] {msg}";

    private static void Append(string line)
    {
        if (_file == null) return;
        lock (_fileLock)
        {
            try { File.AppendAllText(_file, line + Environment.NewLine); }
            catch { /* cannot log the log failure */ }
        }
    }
}

// ── Database helpers ──────────────────────────────────────────────────────────
public static class EconomyDb
{
    // Open a connection with WAL already set via connection string
    public static SQLiteConnection Open()
    {
        var c = new SQLiteConnection(EconomyConfig.ConnStr);
        c.Open();
        using (var cmd = new SQLiteCommand("PRAGMA foreign_keys=ON;", c))
            cmd.ExecuteNonQuery();
        return c;
    }

    // Ensure the user row + current-season row exist (INSERT OR IGNORE)
    public static void EnsureUser(SQLiteConnection c, string userId, string username, int seasonId, string tid)
    {
        using (var cmd = new SQLiteCommand(c))
        {
            cmd.CommandText = @"
                INSERT OR IGNORE INTO users (user_id, username) VALUES (@uid, @uname);
                UPDATE users SET username=@uname, updated_at=datetime('now') WHERE user_id=@uid;
                INSERT OR IGNORE INTO seasonal_stats (user_id, season_id) VALUES (@uid, @sid);";
            cmd.Parameters.AddWithValue("@uid",   userId);
            cmd.Parameters.AddWithValue("@uname", username);
            cmd.Parameters.AddWithValue("@sid",   seasonId);
            cmd.ExecuteNonQuery();
        }
        EconomyLogger.Debug("EnsureUser", $"uid={userId} uname={username} season={seasonId}", tid);
    }

    // Return current active season id
    public static int GetCurrentSeasonId(SQLiteConnection c)
    {
        using (var cmd = new SQLiteCommand(
            "SELECT id FROM seasons ORDER BY id DESC LIMIT 1;", c))
        {
            var r = cmd.ExecuteScalar();
            return r == null ? 1 : Convert.ToInt32(r);
        }
    }

    // Read seasonal_points for one user
    public static int GetSeasonalPoints(SQLiteConnection c, string userId, int seasonId)
    {
        using (var cmd = new SQLiteCommand(
            "SELECT seasonal_points FROM seasonal_stats WHERE user_id=@uid AND season_id=@sid;", c))
        {
            cmd.Parameters.AddWithValue("@uid", userId);
            cmd.Parameters.AddWithValue("@sid", seasonId);
            var r = cmd.ExecuteScalar();
            return r == null ? 0 : Convert.ToInt32(r);
        }
    }

    // Read lifetime_points for one user
    public static int GetLifetimePoints(SQLiteConnection c, string userId)
    {
        using (var cmd = new SQLiteCommand(
            "SELECT lifetime_points FROM users WHERE user_id=@uid;", c))
        {
            cmd.Parameters.AddWithValue("@uid", userId);
            var r = cmd.ExecuteScalar();
            return r == null ? 0 : Convert.ToInt32(r);
        }
    }

    // Compute rank id from seasonal points (0-8; Eternal handled separately)
    public static int ComputeRankId(int points)
    {
        int rankId = 0;
        for (int i = EconomyConfig.RankThresholds.Length - 1; i >= 0; i--)
        {
            if (points >= EconomyConfig.RankThresholds[i]) { rankId = i; break; }
        }
        return rankId;
    }

    // Recalculate rank for a single user and write delta columns
    // Returns (newRankId, oldRankId)
    public static (int newRank, int oldRank) RecalcRank(
        SQLiteConnection c, string userId, int seasonId, string tid)
    {
        int pts    = GetSeasonalPoints(c, userId, seasonId);
        int newRid = ComputeRankId(pts);

        int oldRid;
        using (var cmd = new SQLiteCommand(
            "SELECT rank_id FROM seasonal_stats WHERE user_id=@uid AND season_id=@sid;", c))
        {
            cmd.Parameters.AddWithValue("@uid", userId);
            cmd.Parameters.AddWithValue("@sid", seasonId);
            var r = cmd.ExecuteScalar();
            oldRid = r == null ? 0 : Convert.ToInt32(r);
        }

        int delta = newRid - oldRid;

        using (var cmd = new SQLiteCommand(c))
        {
            cmd.CommandText = @"
                UPDATE seasonal_stats
                   SET rank_id=@rid, rank_change=@delta
                 WHERE user_id=@uid AND season_id=@sid;
                UPDATE users
                   SET rank_change=@delta,
                       lifetime_peak_rank_id = MAX(lifetime_peak_rank_id, @rid),
                       updated_at=datetime('now')
                 WHERE user_id=@uid;";
            cmd.Parameters.AddWithValue("@rid",   newRid);
            cmd.Parameters.AddWithValue("@delta", delta);
            cmd.Parameters.AddWithValue("@uid",   userId);
            cmd.Parameters.AddWithValue("@sid",   seasonId);
            cmd.ExecuteNonQuery();
        }

        EconomyLogger.Debug("RecalcRank",
            $"uid={userId} pts={pts} old={oldRid}({EconomyConfig.RankNames[oldRid]}) " +
            $"new={newRid}({EconomyConfig.RankNames[newRid]}) delta={delta}", tid);

        return (newRid, oldRid);
    }

    // Adjust seasonal AND lifetime points atomically
    public static bool AdjustPoints(
        SQLiteConnection c, string userId, int seasonId, int delta, string tid)
    {
        try
        {
            using (var cmd = new SQLiteCommand(c))
            {
                cmd.CommandText = @"
                    UPDATE seasonal_stats
                       SET seasonal_points = MAX(0, seasonal_points + @d)
                     WHERE user_id=@uid AND season_id=@sid;
                    UPDATE users
                       SET lifetime_points = MAX(0, lifetime_points + @d),
                           updated_at      = datetime('now')
                     WHERE user_id=@uid;";
                cmd.Parameters.AddWithValue("@d",   delta);
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@sid", seasonId);
                cmd.ExecuteNonQuery();
            }
            EconomyLogger.Debug("AdjustPts", $"uid={userId} delta={delta:+#;-#;0}", tid);
            return true;
        }
        catch (Exception ex)
        {
            EconomyLogger.Error("AdjustPts", "Failed", ex, tid);
            return false;
        }
    }
}



// ─────────────────────────────────────────────────────────────────────────────
//  ACTION 5 — RESOLVE BET  (Snapshot → Payout → Recalc → Delta)
//  Trigger: Broadcaster command  !resolvebet <a|b>
//  This is the ONLY place rank recalculation happens.
// ─────────────────────────────────────────────────────────────────────────────

public class CPHInline
{
    // public IInlineInvokeProxy CPH { get; set; }

    public bool Execute()
    {
        string tid  = Guid.NewGuid().ToString("N").Substring(0, 8);
        int    step = 0;
        EconomyLogger.Info("ResolveBet", "ACTION START", tid);

        try
        {
            step = 1;
            CPH.TryGetArg("input0",   out string winningOutcome);  // "a" or "b"
            winningOutcome = (winningOutcome ?? "").Trim().ToLower();
            if (winningOutcome != "a" && winningOutcome != "b")
            {
                CPH.SendMessage("Usage: !resolvebet <a|b>");
                return false;
            }

            step = 2;
            using (var conn = EconomyDb.Open())
            {
                int seasonId = EconomyDb.GetCurrentSeasonId(conn);

                // Fetch the bet
                int    betId = 0;
                string outA = "", outB = "";
                using (var cmd = new SQLiteCommand(
                    "SELECT bet_id, outcome_a, outcome_b FROM active_bets WHERE status IN ('open','locked') LIMIT 1;", conn))
                using (var rdr = cmd.ExecuteReader())
                {
                    if (!rdr.Read())
                    {
                        CPH.SendMessage("❌ No active bet to resolve.");
                        return false;
                    }
                    betId = rdr.GetInt32(0);
                    outA  = rdr.GetString(1);
                    outB  = rdr.GetString(2);
                }
                string winLabel = winningOutcome == "a" ? outA : outB;
                EconomyLogger.Info("ResolveBet", $"Resolving bet#{betId} winner=[{winningOutcome}]{winLabel}", tid);

                step = 3;
                // Collect all entries for this bet
                var winners = new List<(string uid, string uname, int amount)>();
                var losers  = new List<(string uid, string uname, int amount)>();

                using (var cmd = new SQLiteCommand(
                    "SELECT user_id, username, amount, outcome_chosen FROM bet_entries WHERE bet_id=@bid;", conn))
                {
                    cmd.Parameters.AddWithValue("@bid", betId);
                    using (var rdr = cmd.ExecuteReader())
                    {
                        while (rdr.Read())
                        {
                            string uid   = rdr.GetString(0);
                            string uname = rdr.GetString(1);
                            int    amt   = rdr.GetInt32(2);
                            string oc    = rdr.GetString(3);
                            if (oc == winningOutcome)
                                winners.Add((uid, uname, amt));
                            else
                                losers.Add((uid, uname, amt));
                        }
                    }
                }

                step = 4;
                // SNAPSHOT ranks BEFORE payout
                var preRanks = new Dictionary<string, int>();
                foreach (var (uid, _, _) in winners)
                {
                    int r = EconomyDb.ComputeRankId(EconomyDb.GetSeasonalPoints(conn, uid, seasonId));
                    preRanks[uid] = r;
                }
                foreach (var (uid, _, _) in losers)
                {
                    if (!preRanks.ContainsKey(uid))
                    {
                        int r = EconomyDb.ComputeRankId(EconomyDb.GetSeasonalPoints(conn, uid, seasonId));
                        preRanks[uid] = r;
                    }
                }
                EconomyLogger.Info("ResolveBet", $"Pre-payout snapshot: {preRanks.Count} users recorded.", tid);

                step = 5;
                // Payout
                var rankChanges = new List<object>();
                using (var tx = conn.BeginTransaction())
                {
                    foreach (var (uid, uname, amt) in winners)
                    {
                        int payout = amt * EconomyConfig.BET_PAYOUT_MULT;
                        EconomyDb.AdjustPoints(conn, uid, seasonId, payout, tid);

                        // Update lifetime win stats
                        using (var cmd = new SQLiteCommand(conn))
                        {
                            cmd.CommandText = @"
                                UPDATE users
                                   SET lifetime_wins         = lifetime_wins + 1,
                                       lifetime_total_bets   = lifetime_total_bets + 1,
                                       lifetime_points_wagered = lifetime_points_wagered + @amt,
                                       updated_at            = datetime('now')
                                 WHERE user_id=@uid;";
                            cmd.Parameters.AddWithValue("@uid", uid);
                            cmd.Parameters.AddWithValue("@amt", amt);
                            cmd.ExecuteNonQuery();
                        }
                        EconomyLogger.Info("ResolveBet", $"Winner uid={uid} uname={uname} payout={payout}", tid);
                    }

                    foreach (var (uid, uname, amt) in losers)
                    {
                        // Points already deducted on entry; update stats only
                        using (var cmd = new SQLiteCommand(conn))
                        {
                            cmd.CommandText = @"
                                UPDATE users
                                   SET lifetime_losses       = lifetime_losses + 1,
                                       lifetime_total_bets   = lifetime_total_bets + 1,
                                       lifetime_points_wagered = lifetime_points_wagered + @amt,
                                       updated_at            = datetime('now')
                                 WHERE user_id=@uid;";
                            cmd.Parameters.AddWithValue("@uid", uid);
                            cmd.Parameters.AddWithValue("@amt", amt);
                            cmd.ExecuteNonQuery();
                        }
                        EconomyLogger.Info("ResolveBet", $"Loser uid={uid} uname={uname} lost={amt}", tid);
                    }

                    tx.Commit();
                }

                step = 6;
                // RECALCULATE RANKS + compute deltas
                var allUids = new HashSet<string>();
                foreach (var (uid, _, _) in winners) allUids.Add(uid);
                foreach (var (uid, _, _) in losers)  allUids.Add(uid);

                foreach (string uid in allUids)
                {
                    var (newRank, oldRank) = EconomyDb.RecalcRank(conn, uid, seasonId, tid);
                    bool promoted = newRank > oldRank;
                    bool demoted  = newRank < oldRank;

                    // Find uname for overlay payload
                    string uname = "";
                    foreach (var (wu, wn, _) in winners) if (wu == uid) { uname = wn; break; }
                    if (uname == "") foreach (var (lu, ln, _) in losers) if (lu == uid) { uname = ln; break; }

                    rankChanges.Add(new {
                        userId    = uid,
                        username  = uname,
                        oldRank   = EconomyConfig.RankNames[oldRank],
                        newRank   = EconomyConfig.RankNames[newRank],
                        newRankId = newRank,
                        delta     = newRank - oldRank,
                        promoted  = promoted,
                        demoted   = demoted,
                        newRankName = EconomyConfig.RankNames[newRank]
                    });
                }

                step = 7;
                // Mark bet resolved
                using (var cmd = new SQLiteCommand(conn))
                {
                    cmd.CommandText = @"
                        UPDATE active_bets
                           SET status='resolved', winning_outcome=@wo, resolved_at=datetime('now')
                         WHERE bet_id=@bid;";
                    cmd.Parameters.AddWithValue("@wo",  winningOutcome);
                    cmd.Parameters.AddWithValue("@bid", betId);
                    cmd.ExecuteNonQuery();
                }

                step = 8;
                // Broadcast overlay event
                var payload = new {
                    @event      = "bet_resolved",
                    betId       = betId,
                    winOutcome  = winningOutcome,
                    winLabel    = winLabel,
                    winnersCount= winners.Count,
                    losersCount = losers.Count,
                    rankChanges = rankChanges
                };
                CPH.WebsocketBroadcastString(JsonConvert.SerializeObject(payload));

                EconomyLogger.Info("ResolveBet",
                    $"Bet#{betId} resolved. Winners={winners.Count} Losers={losers.Count} RankChanges={rankChanges.Count}", tid);
                CPH.SendMessage($"✅ Bet resolved! [{winLabel}] wins! {winners.Count} winners paid out at 2x. GG!");
            }

            return true;
        }
        catch (Exception ex)
        {
            EconomyLogger.Fatal("ResolveBet", $"Crash at step {step}", ex, tid);
            CPH.SendMessage("❌ Internal error resolving bet. Check logs.");
            return false;
        }
    }
}
