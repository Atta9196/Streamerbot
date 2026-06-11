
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

    // ★ ─── Localized Chat Templates (edit text here, NOT in the action blocks) ───
    // Balance
    public const string MSG_BALANCE             = "@{0} 💰 {1} Fulmini | Grado: {2} | Scommessa Max: {3} Fulmini";
    // Open Bet
    public const string MSG_OPENBET_USAGE       = "Uso: !sfida <titolo> | <opzioneA> | <opzioneB>";
    public const string MSG_BET_ALREADY_ACTIVE  = "❌ C'è già una sfida attiva. Risolvila prima.";
    public const string MSG_BET_OPENED          = "🎲 Sfida APERTA! #{0}: \"{1}\" — [A] {2} | [B] {3} — !sfida a/b <fulmini>";
    public const string MSG_BET_OPEN_ERROR      = "❌ Errore interno apertura sfida. Controlla i log.";
    // Place Bet
    public const string MSG_PLACEBET_USAGE      = "@{0} Uso: !sfida <a|b> <importo>";
    public const string MSG_PLACEBET_CHOOSE     = "@{0} Scegli [a] o [b].";
    public const string MSG_PLACEBET_POSITIVE   = "@{0} L'importo deve essere un numero positivo.";
    public const string MSG_PLACEBET_NO_BET     = "@{0} Nessuna sfida aperta al momento.";
    public const string MSG_PLACEBET_MAX_BET    = "@{0} Scommessa max per grado {1}: {2} Fulmini.";
    public const string MSG_PLACEBET_NO_POINTS  = "@{0} Non hai abbastanza Fulmini! ⚡ (hai {1})";
    public const string MSG_PLACEBET_OK         = "@{0} ✅ Scommessa piazzata! {1} Fulmini su [{2}]. Saldo: {3} Fulmini.";
    public const string MSG_PLACEBET_DOUBLE     = "@{0} Hai già una scommessa attiva in questo turno.";
    public const string MSG_PLACEBET_ERROR      = "❌ Errore interno. Controlla i log.";
    // Lock Bet
    public const string MSG_LOCKBET_NONE        = "❌ Nessuna sfida aperta da bloccare.";
    public const string MSG_LOCKBET_OK          = "🔒 Sfida BLOCCATA — niente più scommesse!";
    // Resolve Bet
    public const string MSG_RESOLVE_USAGE       = "Uso: !risolvisfida <a|b>";
    public const string MSG_RESOLVE_NO_BET      = "❌ Nessuna sfida attiva da risolvere.";
    public const string MSG_RESOLVE_OK          = "✅ Sfida risolta! [{0}] vince! {1} vincitori pagati a 2x. GG!";
    public const string MSG_RESOLVE_ERROR       = "❌ Errore interno risoluzione sfida. Controlla i log.";
    // Annuncio
    public const string MSG_ANNUNCIO_USAGE      = "@{0} Uso: !annuncio <il tuo messaggio>";
    public const string MSG_ANNUNCIO_NO_PTS     = "@{0} Servono {1} Fulmini per !annuncio (ne hai {2}).";
    public const string MSG_ANNUNCIO_OK         = "@{0} 📢 Annuncio inviato! (-{1} Fulmini, saldo: {2})";
    // Season Reset
    public const string MSG_SEASON_RESET        = "🔄 RESET STAGIONE completato! Stagione {0} iniziata. Statistiche lifetime preservate. GL HF! 🎮";
    public const string MSG_SEASON_RESET_ERROR  = "❌ Reset stagione fallito. Controlla i log immediatamente.";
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
//  ACTION 8 — ETERNAL RANK CHECK  (run every 15 minutes via timer)
//  Reads v_eternal_candidates view, sets rank_id=9 for qualifiers,
//  reverts non-qualifiers to their computed rank.
// ─────────────────────────────────────────────────────────────────────────────

public class CPHInline
{
    // public IInlineInvokeProxy CPH { get; set; }

    public bool Execute()
    {
        string tid  = Guid.NewGuid().ToString("N").Substring(0, 8);
        int    step = 0;
        EconomyLogger.Info("EternalCheck", "ACTION START", tid);

        try
        {
            step = 1;
            using (var conn = EconomyDb.Open())
            {
                int seasonId = EconomyDb.GetCurrentSeasonId(conn);

                // Collect current Eternal candidates
                var eternalUids = new HashSet<string>();
                using (var cmd = new SQLiteCommand(
                    "SELECT user_id FROM v_eternal_candidates;", conn))
                using (var rdr = cmd.ExecuteReader())
                {
                    while (rdr.Read())
                        eternalUids.Add(rdr.GetString(0));
                }

                EconomyLogger.Info("EternalCheck", $"Eternal candidates: {eternalUids.Count}", tid);

                step = 2;
                // Fetch all users who currently hold rank_id=9 in seasonal_stats
                var currentEternals = new HashSet<string>();
                using (var cmd = new SQLiteCommand(
                    "SELECT user_id FROM seasonal_stats WHERE season_id=@sid AND rank_id=9;", conn))
                {
                    cmd.Parameters.AddWithValue("@sid", seasonId);
                    using (var rdr = cmd.ExecuteReader())
                        while (rdr.Read())
                            currentEternals.Add(rdr.GetString(0));
                }

                step = 3;
                using (var tx = conn.BeginTransaction())
                {
                    // Grant Eternal to new qualifiers
                    foreach (string uid in eternalUids)
                    {
                        if (!currentEternals.Contains(uid))
                        {
                            using (var cmd = new SQLiteCommand(conn))
                            {
                                cmd.CommandText = @"
                                    UPDATE seasonal_stats
                                       SET rank_id=9, rank_change=1
                                     WHERE user_id=@uid AND season_id=@sid;
                                    UPDATE users
                                       SET lifetime_peak_rank_id=MAX(lifetime_peak_rank_id,9),
                                           updated_at=datetime('now')
                                     WHERE user_id=@uid;";
                                cmd.Parameters.AddWithValue("@uid", uid);
                                cmd.Parameters.AddWithValue("@sid", seasonId);
                                cmd.ExecuteNonQuery();
                            }
                            EconomyLogger.Info("EternalCheck", $"GRANTED Eternal to uid={uid}", tid);
                        }
                    }

                    // Revoke Eternal from users no longer qualifying
                    foreach (string uid in currentEternals)
                    {
                        if (!eternalUids.Contains(uid))
                        {
                            int pts   = EconomyDb.GetSeasonalPoints(conn, uid, seasonId);
                            int newRid = EconomyDb.ComputeRankId(pts);
                            using (var cmd = new SQLiteCommand(conn))
                            {
                                cmd.CommandText = @"
                                    UPDATE seasonal_stats
                                       SET rank_id=@rid, rank_change=-1
                                     WHERE user_id=@uid AND season_id=@sid;";
                                cmd.Parameters.AddWithValue("@rid", newRid);
                                cmd.Parameters.AddWithValue("@uid", uid);
                                cmd.Parameters.AddWithValue("@sid", seasonId);
                                cmd.ExecuteNonQuery();
                            }
                            EconomyLogger.Info("EternalCheck",
                                $"REVOKED Eternal from uid={uid} new rank={EconomyConfig.RankNames[newRid]}", tid);
                        }
                    }

                    tx.Commit();
                }
            }

            EconomyLogger.Info("EternalCheck", "ACTION COMPLETE", tid);
            return true;
        }
        catch (Exception ex)
        {
            EconomyLogger.Fatal("EternalCheck", $"Crash at step {step}", ex, tid);
            return false;
        }
    }
}
