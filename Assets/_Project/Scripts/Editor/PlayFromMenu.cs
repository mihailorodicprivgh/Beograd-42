using UnityEditor;
using UnityEditor.SceneManagement;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Play u Editoru uvek krece od glavnog menija (kao build), bez obzira koja je scena otvorena.
    /// Iskljucuje se u meniju Beograd42/Play od glavnog menija (npr. za brzo testiranje same trke).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromMenu
    {
        private const string Pref = "Beograd42.PlayFromMenu";
        private const string MenuPath = "Beograd42/Play od glavnog menija";

        static PlayFromMenu() => EditorApplication.delayCall += Apply;

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(Pref, true);
            set { EditorPrefs.SetBool(Pref, value); Apply(); }
        }

        [MenuItem(MenuPath)]
        private static void Toggle() => Enabled = !Enabled;

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        private static void Apply()
        {
            EditorSceneManager.playModeStartScene = Enabled
                ? AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Project/Scenes/MainMenu.unity")
                : null;
        }
    }
}
