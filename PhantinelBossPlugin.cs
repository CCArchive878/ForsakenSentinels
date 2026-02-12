using BepInEx;
using HarmonyLib;
using Silksong.AssetHelper.ManagedAssets;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PhantinelBoss;

[BepInAutoPlugin(id: "io.github.ccarchive878.phantinelboss")]
[BepInDependency("org.silksong-modding.fsmutil")]
[BepInDependency("org.silksong-modding.assethelper")]
public partial class PhantinelBossPlugin : BaseUnityPlugin
{

    private static Harmony _harmony = null!;

    private void Awake()
    {
        Logger.LogInfo($"Plugin {Name} ({Id}) has loaded!");
        _harmony = new Harmony("PhantinelBoss");

        var sentinel = ManagedAsset<GameObject>.FromSceneAsset(
        sceneName: "hang_17b",
        objPath: "Boss Scene - To Additive Load/Song Knight");
        var silkfly = ManagedAsset<GameObject>.FromSceneAsset(
        sceneName: "hang_17b",
        objPath: "Boss Scene - To Additive Load/Silkfly Ambient");
        var perchfly = ManagedAsset<GameObject>.FromSceneAsset(
        sceneName: "hang_17b",
        objPath: "Boss Scene - To Additive Load/Silkfly Ambient Perched");

        SceneManager.activeSceneChanged += OnSceneChange;
         
    }

    private void OnSceneChange(Scene oldScene, Scene newScene)
    {

        if (newScene.name == "Organ_01")
        {
            _harmony.UnpatchSelf();
            if (GameManager.GetSaveStatsFromData(GameManager.instance.GetSaveGameData(PlayerData.instance.profileID))
           .saveGameData.playerData.defeatedPhantom != true)
            {
                Logger.LogMessage("Phantom is not defeated on this save file. . .");
                if (GameManager.GetSaveStatsFromData(GameManager.instance.GetSaveGameData(PlayerData.instance.profileID))
                .saveGameData.playerData.wokeSongChevalier == true)
                {
                    Logger.LogMessage(". . . and the Sentinel is awake. Patching in modded encounter. . .");
                    _harmony.PatchAll(typeof(PhantomAndSentiPatches));
                    return;
                }
                else
                {
                    Logger.LogMessage(". . . but the Sentinel remains asleep.");
                }
            }
            else
            {
                Logger.LogMessage("Phantom has already been defeated in this save file!");
                return;
            }
        }
        else
        {
            return;
        }

    }

    private void OnDestroy()
    {
        _harmony.UnpatchSelf();
    }
}
