using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Beograd42.Config;
using UnityEngine;
using UnityEngine.Networking;

namespace Beograd42.Online
{
    /// <summary>
    /// Leaderboard preko Supabase PostgREST-a (UnityWebRequest + korutine, radi i u WebGL buildu).
    /// Rezultati se ne cuvaju u PlayerPrefs - samo u bazi. Poruke o greskama su na srpskom.
    /// </summary>
    public class LeaderboardService : MonoBehaviour
    {
        [Tooltip("Supabase URL i anon kljuc (prazno dok ih korisnik ne upise)")]
        public SupabaseConfig config;
        [Tooltip("Prekid mreznog zahteva posle ovoliko sekundi")]
        public float timeoutSeconds = 10f;

        /// <summary>Jedan red iz tabele public.scores (imena polja prate PostgREST/JSON).</summary>
        [Serializable]
        public class ScoreRow
        {
            public string player_name;
            public int time_ms;
            public string created_at;
        }

        /// <summary>JsonUtility ne ume da parsira niz na vrhu, pa se odgovor umotava u {"items":[...]}.</summary>
        [Serializable]
        private class ScoreList
        {
            public List<ScoreRow> items;
        }

        [Serializable]
        private class ScoreInsert
        {
            public string player_name;
            public string difficulty;
            public int route_km;
            public int time_ms;
        }

        /// <summary>Upisi rezultat. callback(uspeh, porukaOGresci).</summary>
        public void SubmitScore(string playerName, string difficulty, int routeKm, int timeMs, Action<bool, string> callback)
        {
            if (!CheckConfig(out string problem)) { callback?.Invoke(false, problem); return; }

            var row = new ScoreInsert
            {
                player_name = CleanName(playerName),
                difficulty = difficulty,
                route_km = routeKm,
                time_ms = timeMs,
            };
            StartCoroutine(SubmitRoutine(JsonUtility.ToJson(row), callback));
        }

        /// <summary>Najbolji rezultati za tezinu i duzinu. callback(uspeh, redovi, porukaOGresci).</summary>
        public void FetchTop(string difficulty, int routeKm, int limit, Action<bool, List<ScoreRow>, string> callback)
        {
            if (!CheckConfig(out string problem)) { callback?.Invoke(false, null, problem); return; }

            string url = $"{config.TrimmedUrl}/rest/v1/scores" +
                         $"?select=player_name,time_ms,created_at" +
                         $"&difficulty=eq.{UnityWebRequest.EscapeURL(difficulty)}" +
                         $"&route_km=eq.{routeKm}" +
                         $"&order=time_ms.asc&limit={Mathf.Clamp(limit, 1, 100)}";
            StartCoroutine(FetchRoutine(url, callback));
        }

        private IEnumerator SubmitRoutine(string json, Action<bool, string> callback)
        {
            using var request = new UnityWebRequest($"{config.TrimmedUrl}/rest/v1/scores", "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = Mathf.CeilToInt(timeoutSeconds),
            };
            ApplyHeaders(request);
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Prefer", "return=minimal");

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                callback?.Invoke(false, DescribeError(request));
                yield break;
            }
            callback?.Invoke(true, null);
        }

        private IEnumerator FetchRoutine(string url, Action<bool, List<ScoreRow>, string> callback)
        {
            using var request = UnityWebRequest.Get(url);
            ApplyHeaders(request);
            request.timeout = Mathf.CeilToInt(timeoutSeconds);

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                callback?.Invoke(false, null, DescribeError(request));
                yield break;
            }

            ScoreList list = null;
            try
            {
                // odgovor je JSON niz -> umotamo ga da JsonUtility moze da ga procita
                list = JsonUtility.FromJson<ScoreList>("{\"items\":" + request.downloadHandler.text + "}");
            }
            catch (Exception e)
            {
                callback?.Invoke(false, null, "Ne mogu da pročitam odgovor servera: " + e.Message);
                yield break;
            }
            callback?.Invoke(true, list?.items ?? new List<ScoreRow>(), null);
        }

        /// <summary>Zajednicki Supabase headeri (apikey + Bearer anon kljuc).</summary>
        private void ApplyHeaders(UnityWebRequest request)
        {
            request.SetRequestHeader("apikey", config.anonKey.Trim());
            request.SetRequestHeader("Authorization", "Bearer " + config.anonKey.Trim());
        }

        private bool CheckConfig(out string problem)
        {
            if (config == null)
            {
                problem = "Leaderboard nije podešen: nedostaje SupabaseConfig objekat.";
                return false;
            }
            if (!config.IsValid)
            {
                problem = "Leaderboard nije podešen: upiši URL i anon ključ u SupabaseConfig.";
                return false;
            }
            problem = null;
            return true;
        }

        private static string DescribeError(UnityWebRequest request)
        {
            if (request.result == UnityWebRequest.Result.ConnectionError)
                return "Nema veze sa serverom. Proveri internet i pokušaj ponovo.";
            return $"Server je vratio grešku ({(int)request.responseCode}).";
        }

        /// <summary>Ime se trimi i skracuje na 20 znakova (ogranicenje u bazi).</summary>
        private static string CleanName(string playerName)
        {
            string name = string.IsNullOrWhiteSpace(playerName) ? "Trkač" : playerName.Trim();
            return name.Length <= 20 ? name : name.Substring(0, 20);
        }

        /// <summary>milisekunde -> "h:mm:ss" za tabelu.</summary>
        public static string FormatTime(int timeMs)
        {
            var ts = TimeSpan.FromMilliseconds(timeMs);
            return $"{(int)ts.TotalHours}:{ts.Minutes:00}:{ts.Seconds:00}";
        }
    }
}
