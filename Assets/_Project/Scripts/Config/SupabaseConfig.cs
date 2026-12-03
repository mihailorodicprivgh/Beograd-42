using UnityEngine;

namespace Beograd42.Config
{
    /// <summary>
    /// Podaci za Supabase projekat (URL i anon kljuc). Ostaju prazni u repozitorijumu -
    /// korisnik ih upisuje u Inspectoru na svom SupabaseConfig objektu.
    /// </summary>
    [CreateAssetMenu(fileName = "SupabaseConfig", menuName = "Beograd42/Supabase Config")]
    public class SupabaseConfig : ScriptableObject
    {
        [Tooltip("URL projekta, npr. https://abcdefgh.supabase.co")]
        public string url = "";
        [Tooltip("Anon (public) kljuc iz Supabase > Project Settings > API")]
        public string anonKey = "";

        /// <summary>Da li su oba polja popunjena.</summary>
        public bool IsValid => !string.IsNullOrWhiteSpace(url) && !string.IsNullOrWhiteSpace(anonKey);
        /// <summary>URL bez zavrsne kose crte (spaja se sa /rest/v1/...).</summary>
        public string TrimmedUrl => string.IsNullOrEmpty(url) ? "" : url.Trim().TrimEnd('/');
    }
}
