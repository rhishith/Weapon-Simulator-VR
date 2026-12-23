using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VRWeaponSimulator
{
    [Serializable]
    public class ChallengeRecord
    {
        public string weaponId;
        public float bestTimeSeconds;
        public int bestMistakes;
        public string bestRank;
        public int completedRuns;
        public string lastUpdatedUtc;

        public ChallengeRecord Clone()
        {
            return new ChallengeRecord
            {
                weaponId = weaponId,
                bestTimeSeconds = bestTimeSeconds,
                bestMistakes = bestMistakes,
                bestRank = bestRank,
                completedRuns = completedRuns,
                lastUpdatedUtc = lastUpdatedUtc
            };
        }
    }

    [Serializable]
    internal class ChallengeRecordDatabase
    {
        public List<ChallengeRecord> records = new();
    }

    /// <summary>
    /// Persistent JSON store for Armorer Challenge best times, mistake counts, and ranks.
    /// Saved to Application.persistentDataPath/armorer_records.json.
    /// </summary>
    public static class ChallengeRecordStore
    {
        private const string FileName = "armorer_records.json";

        private static Dictionary<string, ChallengeRecord> _cache;
        private static bool _loaded;

        public static string StoragePath => Path.Combine(Application.persistentDataPath, FileName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _cache = null;
            _loaded = false;
        }

        /// <summary>
        /// Returns a copy of the saved record for the given weaponId, or null if none exists.
        /// </summary>
        public static ChallengeRecord GetRecord(string weaponId)
        {
            if (string.IsNullOrWhiteSpace(weaponId))
                return null;

            EnsureLoaded();
            return _cache.TryGetValue(weaponId, out var record) ? record.Clone() : null;
        }

        /// <summary>
        /// Returns copies of all stored challenge records.
        /// </summary>
        public static IReadOnlyList<ChallengeRecord> GetAllRecords()
        {
            EnsureLoaded();
            var list = new List<ChallengeRecord>(_cache.Count);
            foreach (var record in _cache.Values)
            {
                list.Add(record.Clone());
            }
            return list;
        }

        /// <summary>
        /// Records a completed challenge run. A run is a new best when no prior record exists,
        /// timeSeconds is strictly faster, or timeSeconds matches within 0.005s with fewer mistakes.
        /// </summary>
        public static bool RecordRun(string weaponId, float timeSeconds, int mistakes, string rank)
        {
            if (string.IsNullOrWhiteSpace(weaponId))
                return false;

            EnsureLoaded();

            float sanitizedTime = Mathf.Max(0f, timeSeconds);
            int sanitizedMistakes = Mathf.Max(0, mistakes);
            string sanitizedRank = string.IsNullOrWhiteSpace(rank) ? "C" : rank.Trim().ToUpperInvariant();
            string timestamp = DateTime.UtcNow.ToString("o");

            bool isNewBest;
            if (_cache.TryGetValue(weaponId, out var existing))
            {
                existing.completedRuns += 1;
                existing.lastUpdatedUtc = timestamp;

                bool strictlyFaster = sanitizedTime < existing.bestTimeSeconds - 0.005f;
                bool tiedTimeFewerMistakes = Mathf.Abs(sanitizedTime - existing.bestTimeSeconds) <= 0.005f
                    && sanitizedMistakes < existing.bestMistakes;

                isNewBest = existing.bestTimeSeconds <= 0f || strictlyFaster || tiedTimeFewerMistakes;
                if (isNewBest)
                {
                    existing.bestTimeSeconds = sanitizedTime;
                    existing.bestMistakes = sanitizedMistakes;
                    existing.bestRank = sanitizedRank;
                }
            }
            else
            {
                isNewBest = true;
                _cache[weaponId] = new ChallengeRecord
                {
                    weaponId = weaponId,
                    bestTimeSeconds = sanitizedTime,
                    bestMistakes = sanitizedMistakes,
                    bestRank = sanitizedRank,
                    completedRuns = 1,
                    lastUpdatedUtc = timestamp
                };
            }

            SaveToDisk();
            return isNewBest;
        }

        /// <summary>
        /// Clears all saved records from memory and removes the JSON file on disk.
        /// </summary>
        public static void ResetAllRecords()
        {
            _cache = new Dictionary<string, ChallengeRecord>(StringComparer.OrdinalIgnoreCase);
            _loaded = true;

            try
            {
                string path = StoragePath;
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ChallengeRecordStore] Failed to delete records file: {ex.Message}");
            }
        }

        private static void EnsureLoaded()
        {
            if (_loaded && _cache != null)
                return;

            _cache = new Dictionary<string, ChallengeRecord>(StringComparer.OrdinalIgnoreCase);
            _loaded = true;

            string path = StoragePath;
            if (!File.Exists(path))
                return;

            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                    return;

                var db = JsonUtility.FromJson<ChallengeRecordDatabase>(json);
                if (db == null || db.records == null)
                    return;

                for (int i = 0; i < db.records.Count; i++)
                {
                    var rec = db.records[i];
                    if (rec == null || string.IsNullOrWhiteSpace(rec.weaponId))
                        continue;

                    _cache[rec.weaponId] = rec;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ChallengeRecordStore] Failed to load '{path}': {ex.Message}");
            }
        }

        private static void SaveToDisk()
        {
            if (_cache == null)
                return;

            var db = new ChallengeRecordDatabase();
            foreach (var record in _cache.Values)
            {
                db.records.Add(record);
            }

            try
            {
                string path = StoragePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string json = JsonUtility.ToJson(db, true);
                File.WriteAllText(path, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ChallengeRecordStore] Failed to save records: {ex.Message}");
            }
        }
    }
}
