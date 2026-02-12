using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using HarmonyLib.Tools;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using Silksong.AssetHelper.ManagedAssets;
using Silksong.FsmUtil;
using System;
using System.Collections;
using System.Linq;
using System.Reflection; 
using TeamCherry.Localization;
using tk2dRuntime.TileMap;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PhantinelBoss;

/// <summary>
/// PhantomPatches methods for the mod.
/// </summary>
internal static class PhantomAndSentiPatches
{

    /// <summary>
    /// Modify the boss behavior.
    /// </summary>
    /// <param name="__instance">The instance.</param>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayMakerFSM), "Start")]
    private static void ModifyPhantom(PlayMakerFSM __instance)
    {
        if (__instance.name == "Phantom" && __instance.FsmName == "Control" &&
            __instance.gameObject.layer == LayerMask.NameToLayer("Enemies")) {
            __instance.gameObject.AddComponent<PhantinelComponent>();
        }
    }



        /// <summary>
        /// Change Phantom's boss title.
        /// </summary>
        /// <param name="key">The language key associated with a text value.</param>
        /// <param name="sheetTitle">The sheet title containing the language key and text value.</param>
        /// <param name="__result">The resulting localized text.</param>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(Language), nameof(Language.Get), typeof(string), typeof(string))]
    private static void ChangePhantomTitle(string key, ref string __result)
    {
        __result = key switch
        {
            "PHANTOM_SUPER" => Language.CurrentLanguage() switch
            {
                LanguageCode.EN => "Forsaken",
                _ => __result
            },
            "PHANTOM_MAIN" => Language.CurrentLanguage() switch
            {
                LanguageCode.EN => "Sentinels",
                _ => __result
            },
            _ => __result
        };
    }

}






internal class PhantinelComponent : MonoBehaviour
{

    private ManagedAsset<GameObject> sentinel;
    private ManagedAsset<GameObject> silkfly;
    private ManagedAsset<GameObject> perchfly;
    private GameObject? ambientFly;
    private GameObject? perchedFly;
    private GameObject[] arenaFlies = null!;

    ManualLogSource l = BepInEx.Logging.Logger.CreateLogSource("ComponentLogger");
    private PlayMakerFSM _phanControl = null!;
    private GameObject senti = null!;
    private GameObject TeamWind = null!;
    private PlayMakerFSM _senControl = null!;

    private SendEventByName sendToPhan = null!;
    private SendEventByName sendToSenti = null!;

    private void Awake()
    {
        var l = BepInEx.Logging.Logger.CreateLogSource("ComponentLogger");

        sentinel = ManagedAsset<GameObject>.FromSceneAsset(
        sceneName: "hang_17b",
        objPath: "Boss Scene - To Additive Load/Song Knight");

        silkfly = ManagedAsset<GameObject>.FromSceneAsset(
        sceneName: "hang_17b",
        objPath: "Boss Scene - To Additive Load/Silkfly Ambient");
        perchfly = ManagedAsset<GameObject>.FromSceneAsset(
        sceneName: "hang_17b",
        objPath: "Boss Scene - To Additive Load/Silkfly Ambient Perched");

        StartCoroutine(SetupBoss());
    }
    private IEnumerator SetupBoss()
    {
        sentinel.Load();
        silkfly.Load();
        perchfly.Load();
        yield return new WaitUntil(() => sentinel.IsLoaded && silkfly.IsLoaded && perchfly.IsLoaded);
        yield return sentinel.Handle;

        if (sentinel.Handle.OperationException != null)
        {
            l.LogError($"Error loading asset: {sentinel.Handle.OperationException}");
            yield break;
        }
        if (silkfly.Handle.OperationException != null)
        {
            l.LogError($"Error loading asset: {silkfly.Handle.OperationException}");
            yield break;
        }
        if (perchfly.Handle.OperationException != null)
        {
            l.LogError($"Error loading asset: {perchfly.Handle.OperationException}");
            yield break;
        }

        senti = sentinel.InstantiateAsset();
        senti.name = "Second Sentinel";

        senti.transform.position = new Vector3(76.5f, 106);
        senti.transform.localScale = new Vector3(-1, 1, 1);
        senti.SetActive(true);

        ambientFly = silkfly.InstantiateAsset();
        ambientFly.name = "Silkfly Normal";
        perchedFly = perchfly.InstantiateAsset();
        perchedFly.name = "Silkfly Perched";


        GetComponents();
        EventSenders();
        FixSenti();
        SetupSilkflies();
        CoordinateIntro();
        DeathManager();
        CoordinateHealth();
        PrepareTeamBlast();
        TeamAttack();

    }

    /// <summary>
    /// Gets important control FSMs.
    /// </summary>
    private void GetComponents()
    {
        _phanControl = gameObject.LocateMyFSM("Control");
        _senControl = senti.LocateMyFSM("Control");
        return;

    }

    private void EventSenders()
    {
        FsmEvent inter = new FsmEvent("TEAM NEXT");

        FsmEventTarget target_Phantom = new FsmEventTarget();
        target_Phantom.gameObject = new FsmOwnerDefault { gameObject = _phanControl.gameObject, ownerOption = OwnerDefaultOption.SpecifyGameObject };
        target_Phantom.target = FsmEventTarget.EventTarget.GameObject;
        sendToPhan = new SendEventByName
        {
            eventTarget = target_Phantom,
            sendEvent = "TEAM NEXT",
            delay = 1,
            everyFrame = true
        };

        FsmEventTarget target_Senti = new FsmEventTarget();
        target_Senti.gameObject = new FsmOwnerDefault { gameObject = senti, ownerOption = OwnerDefaultOption.SpecifyGameObject };
        target_Senti.target = FsmEventTarget.EventTarget.GameObject;
        sendToSenti = new SendEventByName
        {
            eventTarget = target_Senti,
            sendEvent = "TEAM NEXT",
            delay = 1,
            everyFrame = true
        };
    }

    /// <summary>
    /// Fix any errors caused by moving Second Sentinel to Phantom's arena.
    /// </summary>
    private void FixSenti()
    {
        //Prevent pre-fight dialogue from occuring:
        FsmUtil.ChangeTransition(_senControl, "Init", "UNENCOUNTERED", "Encountered");

        //Prevent Senti's boss title from appearing:
        _senControl.GetState("Battle Start").Actions[6].enabled = false;

        //Change Senti's multi-hits to reflect the Exhaust Organ wall coordinates:
        var multiHit = senti.LocateMyFSM("Save Hero");
        foreach (var act in FsmUtil.GetState(multiHit, "State 2").Actions)
        {
            if (act is FloatClamp clamp)
            {
                clamp.minValue = 72.15f;
                clamp.maxValue = 96.85f;
            }
        }
        foreach (var act in FsmUtil.GetState(_senControl, "Dash Slash 3").Actions)
        {
            if (act is FloatClamp clamp)
            {
                clamp.minValue = 72.15f;
                clamp.maxValue = 96.85f;
            }
        }

        //Stop Senti from clipping into the ground:
        senti.AddComponent<ConstrainPosition>();
        var c = senti.GetComponent<ConstrainPosition>();
        c.constrainY = true;
        c.yMin = 104f;
        c.yMax = 200;
    }

    private void SetupSilkflies()
    {

        ambientFly.GetComponent<PersistentBoolItem>().enabled = false;
        perchedFly.GetComponent<PersistentBoolItem>().enabled = false;

        float[] xFly = [103.234f, 105.489f, 127.9104f];
        float[] yFly = [87, 75.8677f, 91.0935f];
        float[] xSit = [101.3855f, 104.6476f, 110, 115];

        //Add Silkflies on the path to the arena:       
        for (int f = 0; f < 3; f++)
        {
            var flyer = Instantiate(ambientFly);
            flyer.name = "Silkfly Path Air " + f;
            flyer.transform.position = new Vector3(xFly[f], yFly[f], transform.position.z);
            flyer.SetActive(true);
        }
        for (int s = 0; s < 4; s++)
        {
            var pflyer = Instantiate(perchedFly);
            pflyer.name = "Silkfly Path Perched " + s;
            pflyer.transform.position = new Vector3(xSit[s], 104.5677f, transform.position.z);
            pflyer.SetActive(true);
        }

        //Add Silkflies to the arena background:
        ambientFly.GetComponent<PlayMakerFSM>().enabled = false;
        perchedFly.GetComponent<PlayMakerFSM>().enabled = false;
        ambientFly.transform.GetChild(0).gameObject.SetActive(false);
        ambientFly.transform.GetChild(1).gameObject.SetActive(false);
        perchedFly.transform.GetChild(0).gameObject.SetActive(false);
        perchedFly.transform.GetChild(1).gameObject.SetActive(false);

        var set1 = 0;
        float[] listenX =  [75, 80, 87.654f, 78];
        for (int a = 0; a < 4; a++)
        {
            float listenY = UnityEngine.Random.Range(-1, 1.5f);
            float z = 0;
            if (a == 0 && a == 3) { z = 3.615f; }
            else { z = 4; }

            var pFly = Instantiate(perchedFly);
            pFly.name = "Silkfly Arena Perched " + a;
            pFly.transform.position = new Vector3(82.6914f + set1, 107.7305f, z);
            pFly.SetActive(true);

            var aFly = Instantiate(ambientFly);
            aFly.name = "Silkfly Arena Air " + a;
            aFly.transform.position = new Vector3(listenX[a], 107 + listenY, ambientFly.transform.position.z);
            aFly.SetActive(true);

            arenaFlies = arenaFlies.AddToArray<GameObject>(aFly);
            arenaFlies = arenaFlies.AddToArray<GameObject>(pFly);
            set1 += 1;
        }

        ambientFly.SetActive(false);
        perchedFly.SetActive(false);

    }

    private void CoordinateIntro()
    {
        var _sceneCtrl = GameObject.Find("Boss Scene").LocateMyFSM("Control");

        //Disable steam hazards to achieve a more relaxed and quiet atmosphere:
        GameObject.Find("Exhaust Column New").SetActive(false);
        GameObject.Find("Exhaust Column New (1)").SetActive(false);
        GameObject.Find("Exhaust Column New (2)").SetActive(false);
        GameObject.Find("Exhaust Column New (3)").SetActive(false);
        GameObject.Find("Exhaust Column Timer (1)").SetActive(false);


        //Remove Senti's alert range to make activation dependent on external signal:
        _senControl.GetState("Enc Dormant").Actions[2].enabled = false;


        //Make Phantom sing in the Dormant state. Adorable!
        EnemySingControl aud = (EnemySingControl)_phanControl.GetState("Sing").Actions[3];
        RandomAudioClipTable singPlay = (RandomAudioClipTable)aud.singAudioTable.value;
        GameObject organPlayer = GameObject.Find("Organ Phantom");
        //AddAudioSource to Organ Phantom:
        AudioSource source = organPlayer.AddComponent<AudioSource>();
        source.enabled = false;
        source.clip = singPlay.clips[0].Clip;
        source.volume = 0.85f;
        source.pitch = 1;
        source.minDistance = 50;
        source.maxDistance = 175;
        source.loop = false;
        source.playOnAwake = true;
        source.mute = false;
        //A new state needs to be created in the boss scene fsm, as adding the sing action to the normal Init state would occur too late (thanks to al3ks1s and Kaykao for figuring this one out!)
        FsmState singInit = new FsmState(_sceneCtrl.fsm);
        singInit.name = "Sing Init";
        singInit.Actions = new FsmStateAction[]
        {
            new PhantomSingCute(singPlay, source, HeroController.instance.gameObject), _sceneCtrl.GetStateAction("Init", 11)
        };
        _sceneCtrl.AddState(singInit);
        _sceneCtrl.ChangeTransition("Init", "ENTER", "Sing Init");
        _sceneCtrl.AddTransition("Sing Init", "ENTER", "Enter");
        //Force early exit of normal Init state to work properly with the above:
        _sceneCtrl.SendEvent("ENTER");


        //Shorten Phantom's pause before organ hit (purely stylistic choice):
        Wait enWait = (Wait)_sceneCtrl.GetState("Enter").Actions[3];
        enWait.time = 0.8f;

        //Send WAKE event to Senti partway through Phantom intro.
        SendEventByName start = new SendEventByName();
        start.sendEvent = "WAKE";
        start.delay = 0;
        start.everyFrame = true;
        FsmEventTarget target_boss = new FsmEventTarget();
        target_boss.gameObject = new FsmOwnerDefault { gameObject = senti, ownerOption = OwnerDefaultOption.SpecifyGameObject };
        target_boss.target = FsmEventTarget.EventTarget.GameObject;
        start.eventTarget = target_boss;
        _sceneCtrl.AddAction("FG Column", start);

        //Make Phantom's arrival fog column appear on the right side of the arena:
        GameObject.Find("Fog Column FG").transform.position = new Vector3(14.23f, 0);
        var col = GameObject.Find("Fog Column Antic");
        col.transform.position = new Vector3(col.transform.position.x + 14.23f, col.transform.position.y);
        var Dmg = (ActivateGameObject)_sceneCtrl.GetState("FG Column").Actions[2];
        GameObject fDmg = Dmg.gameObject.gameObject.value;
        fDmg.transform.position = new Vector3(transform.position.x + 14.23f, transform.position.y);
        gameObject.transform.position = new Vector3(transform.position.x + 14.23f, transform.position.y);
        _phanControl.AddAction("Start Pause", _phanControl.GetState("Evade Antic").Actions[0]); //(FaceObject)

    }

    private void DeathManager()
    {
        //Make Senti vanish on death explosion (post battle dialogue isn't the best idea here... sorry Senti). FYI I don't think the next two lines achieve anything:
        _senControl.AddAction("Enc End Pause", new SetMeshRenderer { gameObject = new FsmOwnerDefault { gameObject = senti, ownerOption = OwnerDefaultOption.SpecifyGameObject }, active = false });
        _senControl.RemoveTransition("Enc End Pause", "FINISHED");
        //HIDE SENTI'S BODY PLEASE THANKS OKAY (and send death memo to Phantom):
        var corpse = senti.transform.GetChild(40);
        var corpseControl = corpse.gameObject.LocateMyFSM("Death");
        corpseControl.RemoveTransition("Blow", "FINISHED");
        corpseControl.AddAction("Blow", new SetPosition2D
        {
            GameObject = new FsmOwnerDefault { gameObject = corpse.gameObject, ownerOption = OwnerDefaultOption.SpecifyGameObject },
            Vector = new Vector2(80, 200),
            Space = Space.World,
            EveryFrame = false
        });
        corpseControl.AddAction("Blow", sendToPhan);


        //Make Phantom skip death/cross stitch cutscene:
        Tk2dPlayAnimationWithEvents d = (Tk2dPlayAnimationWithEvents)_phanControl.GetState("Final Parry").Actions[6];
        d.clipName = "Death Stagger";
        _phanControl.AddAction("Final Parry", new NextFrameEvent { sendEvent = FsmEvent.GetFsmEvent("NEXT") });
        _phanControl.ChangeTransition("Final Parry", "NEXT", "Death Steam");
        var f = _phanControl.GetState("Final Parry");
        f.Actions[16].enabled = false;
        f.Actions[13].enabled = false;
        f.Actions[12].enabled = false;
        _phanControl.AddAction("Death Explode", new SetMeshRenderer { gameObject = new FsmOwnerDefault { ownerOption = OwnerDefaultOption.UseOwner }, active = false });
        _phanControl.AddAction("Death Steam", new RaisePhantom(gameObject));

        //Stop Cross Stitch fade-to-black until both are dead:
        FsmState DeadWaitP = new FsmState(_phanControl.fsm);
        DeadWaitP.Name = "Death Wait Phantom";
        _phanControl.AddState(DeadWaitP);
        _phanControl.ChangeTransition("Death Explode", "FINISHED", "Death Wait Phantom");
        _phanControl.AddTransition("Death Wait Phantom", "TEAM NEXT", "Fade To Black");

        _senControl.AddAction("Enc End Pause", sendToPhan);

    }

    private void CoordinateHealth()
    {
        SetHP halfPhantom = new SetHP
        {
            target = new FsmOwnerDefault { gameObject = _phanControl.gameObject, ownerOption = OwnerDefaultOption.SpecifyGameObject },
            hp = 325
        };
        SetHP halfSenti = new SetHP
        {
            target = new FsmOwnerDefault { gameObject = senti, ownerOption = OwnerDefaultOption.SpecifyGameObject },
            hp = 400,
        };

        _phanControl.AddAction("Dragoon Rage", halfSenti);

        SubtractHP PhanDown = new SubtractHP
        {
            target = new FsmOwnerDefault { gameObject = senti, ownerOption = OwnerDefaultOption.SpecifyGameObject },
            amount = (int)senti.GetComponent<HealthManager>().hp / 2
        };
        SubtractHP SentiDown = new SubtractHP
        {
            target = new FsmOwnerDefault { ownerOption = OwnerDefaultOption.UseOwner },
            amount = (int)_phanControl.gameObject.GetComponent<HealthManager>().hp / 2
        };

        _phanControl.AddAction("Death Explode", PhanDown);
        _senControl.AddAction("Enc End Pause", SentiDown);

        //Senti has no Phase 2 activation state to add halfPhantom to, so we'll create one here.
        FsmState P2Antic = new FsmState(_senControl.fsm);
        P2Antic.Name = "Phase 2 Antic";
        _senControl.AddState(P2Antic);

        BoolTest SentiP2 = new BoolTest
        {
            boolVariable = _senControl.GetBoolVariable("P2"),
            isTrue = FsmEvent.GetFsmEvent("WAKE"),
            isFalse = FsmEvent.GetFsmEvent("WALL"), //should do nothing
            everyFrame = false
        };

        _senControl.InsertAction("Idle", SentiP2, 0);
        _senControl.InsertAction("Move Choice", SentiP2, 0);
        _senControl.InsertAction("Do Move", SentiP2, 0);
        _senControl.AddTransition("Idle", "WAKE", "Leave Antic");
        _senControl.AddTransition("Move Choice", "WAKE", "Leave Antic");
        _senControl.AddTransition("Do Move", "WAKE", "Leave Antic");
        _senControl.ChangeTransition("Leave Jump", "FINISHED", "Phase 2 Antic");

        P2Antic.Actions = new FsmStateAction[] { halfPhantom, sendToPhan };



    }

    private void PrepareTeamBlast()
    {
        SpawnObjectFromGlobalPool s = (SpawnObjectFromGlobalPool)_senControl.GetStateAction("WindSlash", 9);
        var norm = s.gameObject.value;
        if (norm != null)
        {
            var blast = Instantiate(norm);
            blast.SetActive(false);
            blast.name = "Team Wind Blast Base";
            TeamWind = blast;
        }
    }

    private void TeamAttack()
    {
        FsmOwnerDefault OwnerS = new FsmOwnerDefault { gameObject = senti, ownerOption = OwnerDefaultOption.SpecifyGameObject };
        FsmInt RBlast = _senControl.AddIntVariable("Rage Blasts");


        //Create a new state for Phantom to await Senti's phase two. The equivalent state for Senti is created in the HealthManager.
        FsmState PListen = new FsmState(_phanControl.fsm);
        PListen.Name = "Phantom Ally Wait";
        _phanControl.AddState(PListen);
        PListen.Actions = new FsmStateAction[] {
            new SetPosition2D{
            GameObject = new FsmOwnerDefault { gameObject = _phanControl.gameObject, ownerOption = OwnerDefaultOption.SpecifyGameObject },
            Vector = new Vector2(84.5f, 122.2f),
            Space = Space.World,
            EveryFrame = true
          },
            new BoolTest
          {
            boolVariable = _phanControl.GetBoolVariable("Did Rage"),
            isTrue = FsmEvent.GetFsmEvent("NEXT")
          },

        }; //Allows for early exit on repeated dragoons.

        _phanControl.AddTransition("Dragoon Away", "RAGE", "Phantom Ally Wait");

        //Enter condition:
        _phanControl.AddAction("Dragoon Away", new BoolTest
        {
            boolVariable = _phanControl.GetBoolVariable("Raging"),
            isTrue = FsmEvent.GetFsmEvent("RAGE")
        });


        //Other Actions for Senti's P2 Antic:
        _senControl.AddAction("Phase 2 Antic", new SetPosition2D
        {
            GameObject = OwnerS,
            Vector = new Vector2(85, 132),
            Space = Space.World,
            EveryFrame = false
        });

        _senControl.AddAction("Phase 2 Antic", new SetVelocityByScale
        {
            gameObject = new FsmOwnerDefault { gameObject = senti, ownerOption = OwnerDefaultOption.SpecifyGameObject },
            speed = 0,
            ySpeed = 0,
            everyFrame = true
        });

        _senControl.AddAction("Phase 2 Antic", new SetIntValue
        {
            intVariable = _senControl.GetIntVariable("Rage Blasts"),
            intValue = 4,
            everyFrame = false
        });

        _senControl.AddAction("Phase 2 Antic", new ScaleChange(senti, -1));

        _senControl.AddAction("Phase 2 Antic", new PrepP2(_senControl));


        //Create state where Phantom roars:

        FsmState AirYell = new FsmState(_phanControl.fsm);
        AirYell.Name = "Air Roar";
        AirYell.Actions = new FsmStateAction[]
        {
            _phanControl.GetState("Dragoon Roar").Actions[1], _phanControl.GetState("Dragoon Roar").Actions[2],
            _phanControl.GetState("Dragoon Roar").Actions[4],
            new Wait{time = 1.5f, finishEvent = FsmEvent.GetFsmEvent("NEXT")},
            new SetPosition2D
            {
            GameObject = new FsmOwnerDefault { gameObject = _phanControl.gameObject, ownerOption = OwnerDefaultOption.SpecifyGameObject },
            Vector = new Vector2(_phanControl.GetFloatVariable("Dragoon X").value, _phanControl.GetFloatVariable("Dragoon Y").value),
            Space = Space.World,
            EveryFrame = true
            },
            new ActivateSilkflies(arenaFlies)
        };

        _phanControl.AddState(AirYell);


        //Create a state in Phantom's fsm to wait + tell Senti to begin team attack behaviour:
        FsmState StartTeam = new FsmState(_phanControl.fsm);
        StartTeam.Name = "Start Team Attack";
        StartTeam.Actions = new FsmStateAction[] { sendToSenti, new Wait { time = 1.91f, finishEvent = FsmEvent.GetFsmEvent("NEXT") } }; // was 2 for wait, adjust though bc neither is right
        _phanControl.AddState(StartTeam);
        //Alter Dragoon Drop Time variable to fit with Senti's attacks:
        var dropTime = (SetFloatValue)_phanControl.GetState("Dragoon Rage").Actions[3];
        dropTime.floatValue = .95f;


        //Create state where Senti goes to the bottom right of the arena:
        FsmState Descend = new FsmState(_senControl.fsm);
        Descend.Name = "Team Descend";
        Descend.Actions = new FsmStateAction[]
        {
            new Tk2dPlayAnimation
            {
                gameObject = OwnerS,
                animLibName = "",
                clipName = "Dive Attack"
            },
            new AnimatePositionTo
            {
                gameObject = new FsmOwnerDefault{ gameObject = senti, ownerOption = OwnerDefaultOption.UseOwner },
                toValue = new Vector3(95.2224f, 106, 0),
                localSpace = false,
                time = new FsmFloat(0.45f),
                speed = new FsmFloat(1f),
                delay = new FsmFloat(0f),
                easeType = EaseFsmAction.EaseType.linear,
                reverse = false,
                realTime = false
            },
            new SetIsKinematic2d
            {
                gameObject = OwnerS,
                isKinematic = false
            },
            _senControl.GetStateAction("Rapid Slash Connect", 5) //send STUN CONTROL STOP event
        };

        _senControl.AddState(Descend);


        //Create States for Senti telegraph:
        FsmState WindUp = new FsmState(_senControl.fsm);
        WindUp.Name = "Team Pos";
        WindUp.Actions = new FsmStateAction[] {
            new Tk2dPlayAnimationWithEvents
            {
                gameObject = new FsmOwnerDefault { gameObject = senti, ownerOption = OwnerDefaultOption.UseOwner },
                clipName = "Wind Slash Antic",
                animationCompleteEvent = FsmEvent.GetFsmEvent("FINISHED")
            },
            new AnimatePositionTo
            {
                gameObject = new FsmOwnerDefault{ gameObject = senti, ownerOption = OwnerDefaultOption.SpecifyGameObject },
                toValue = new Vector3(95.2224f, 107.85f, 0),
                localSpace = false,
                time = new FsmFloat(0.15f),
                speed = new FsmFloat(1f),
                delay = new FsmFloat(0f),
                easeType = EaseFsmAction.EaseType.linear,
                reverse = false,
                realTime = false
            },
            new SetGravity2dScale
            {
                gameObject = OwnerS,
                gravityScale = 0
            },
           new ScaleChange(senti, 1),
        };
        _senControl.AddState(WindUp);


        //Create Dragoon Focus clone to act as Senti's telegraph:
        var clone = Instantiate(_phanControl.transform.GetChild(12));
        clone.gameObject.name = "Senti Focus";
        clone.SetRotationZ(270);

        FsmState ChargeUp = new FsmState(_senControl.fsm);
        ChargeUp.Name = "Team Charge";
        ChargeUp.Actions = new FsmStateAction[] {
            new Wait{time = 1, finishEvent = FsmEvent.GetFsmEvent("FINISHED")},
            new ObjectJitter {
                gameObject = new FsmOwnerDefault{gameObject = senti, ownerOption = OwnerDefaultOption.SpecifyGameObject},
                x = .45f,
                y = .45f,
                z = 0,
                allowMovement = false,
                limitFps = 0
            },
            new ActivateGameObject
            {
                gameObject = new FsmOwnerDefault{ gameObject = clone.gameObject, ownerOption = OwnerDefaultOption.SpecifyGameObject},
                activate = true,
                recursive = false,
                resetOnExit = false,
                everyFrame = false
            },
            new SetPosition2D
            {
                GameObject = new FsmOwnerDefault{gameObject = clone.gameObject, ownerOption = OwnerDefaultOption.SpecifyGameObject },
                Vector = new Vector2(72.75f, 107.5f),
                Space = Space.World,
                EveryFrame = false
            }
        };
        _senControl.AddState(ChargeUp);


        //Add State to launch Enlarged Wind Blade:
        SetVelocityByScale sp = (SetVelocityByScale)_senControl.GetState("WindSlash").Actions[11];
        var thing = sp.gameObject;

        FsmState TeamBlast = new FsmState(_senControl.fsm);
        TeamBlast.Name = "Team Blast";
        TeamBlast.Actions = new FsmStateAction[]
        {
            _senControl.GetState("WindSlash").Actions[2], _senControl.GetState("WindSlash").Actions[3],
            _senControl.GetState("WindSlash").Actions[5], _senControl.GetState("WindSlash").Actions[6],
            _senControl.GetState("WindSlash").Actions[10],
            new TeamBlastInst(TeamWind),
        };
        _senControl.AddState(TeamBlast);

        //State to check if more blasts should be done:
        FsmState More = new FsmState(_senControl.fsm);
        More.Name = "Team Repeat?";
        More.Actions = new FsmStateAction[]{ new IntAdd
        {
            intVariable = _senControl.GetIntVariable("Rage Blasts"),
            add = -1,
            everyFrame = false
        },
        new IntCompare
        {
            integer1 = _senControl.GetIntVariable("Rage Blasts"),
            integer2 = 0,
            lessThan = FsmEvent.GetFsmEvent("CANCEL"),
            equal = FsmEvent.GetFsmEvent("CANCEL"),
        },
        new Wait
        {
            time = 1,
            finishEvent = FsmEvent.GetFsmEvent("FINISHED")
        }
       };

        _senControl.AddState(More);

        //Transitions:
        _phanControl.AddTransition("Phantom Ally Wait", "NEXT", "Pos");
        _phanControl.AddTransition("Phantom Ally Wait", "TEAM NEXT", "Air Roar");
        _phanControl.AddTransition("Air Roar", "NEXT", "Start Team Attack");
        _phanControl.AddTransition("Start Team Attack", "NEXT", "Pos");

        _senControl.AddTransition("Phase 2 Antic", "TEAM NEXT", "Team Descend");
        _senControl.AddTransition("Team Descend", "FINISHED", "Team Pos");
        _senControl.AddTransition("Team Pos", "FINISHED", "Team Charge");
        _senControl.AddTransition("Team Charge", "FINISHED", "Team Blast");
        _senControl.AddTransition("Team Blast", "FINISHED", "Team Repeat?");
        _senControl.AddTransition("Team Repeat?", "FINISHED", "Team Pos");
        _senControl.AddTransition("Team Repeat?", "CANCEL", "Jump Fall");
        _senControl.AddAction("Jump Fall", new SetGravity2dScale
        {
            gameObject = OwnerS,
            gravityScale = _senControl.GetFloatVariable("Gravity"),
        });
        _senControl.AddAction("Jump Fall", _senControl.GetStateAction("Dash Slash End 2", 2));//send STUN CONTROL START event
    }
}