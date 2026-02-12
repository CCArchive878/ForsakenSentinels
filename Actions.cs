using BepInEx.Logging;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using Mono.Security.Authenticode;
using Silksong.FsmUtil;
using System;
using UnityEngine;
using static TeamCherry.DebugMenu.DebugMenu;
using static TMPro.SpriteAssetUtilities.TexturePacker_JsonArray;

namespace PhantinelBoss;

public class RaisePhantom : FsmStateAction
{
    private GameObject Phantom;
    public RaisePhantom(GameObject go)
    {
        Phantom = go;
    }

    private void DieLift()
    {
        if (Phantom.transform.position.y >= 106)
        {
            return;
        }
        Phantom.transform.SetPositionY(105.765f);
    }

    public override void OnEnter()
    {
        if(Phantom == null) { Finish(); }
        DieLift();

        Finish();
    }
}
public class PrepP2 : FsmStateAction
{
    private PlayMakerFSM Senti;
    public PrepP2(PlayMakerFSM _control)
    {
        Senti = _control;
    }

    private void Prep()
    {
        Senti.RemoveTransition("Idle", "WAKE");
        Senti.RemoveTransition("Do Move", "WAKE");
        Senti.RemoveTransition("Move Choice", "WAKE");
    }

    public override void OnEnter()
    {
        if(Senti == null) { Finish(); }
        Prep();
        Finish();
    }
}

public class ScaleChange : FsmStateAction
{
    private GameObject go;
    private int x;
    private float y;
    private bool frame;

    public ScaleChange(GameObject ThingtoScale, int xScale)
    {
        go = ThingtoScale;
        x = xScale;
    }


    private void DoScaleChange()
    {
        go.transform.SetScaleX(x);
    }

    public override void OnEnter()
    {
        if (go == null) { Finish(); }
        if (frame != true)
        {
            DoScaleChange();
            Finish();
        }
    }
}
  
public class TeamBlastInst : FsmStateAction {

    public GameObject blast;
    public TeamBlastInst(GameObject BlastGO)
    {
        blast = BlastGO;

    }

    public override void OnEnter()
    { 
        SetUp();
        Finish();
    }
    
    private void SetUp()
    {
        var clone = UnityEngine.Object.Instantiate(blast);
        clone.transform.position = new Vector3(94.2f, GameObject.Find("Projectile Point").transform.position.y, GameObject.Find("Projectile Point").transform.position.z);
        clone.transform.localScale = new Vector3(1.65f, 2f, 1);
        clone.name = "TEAMATTACKNEW";
        clone.GetComponent<PolygonCollider2D>().enabled = true;
        clone.SetActive(true);

        var body = clone.GetComponent<Rigidbody2D>();
        body.linearVelocityX = -50; //Debated making this higher to go better with Dragoon timing, but... it's fun this way tbh
       
    }
}

public class ActivateSilkflies : FsmStateAction
{

    public GameObject[] Flies = null!;

    public ActivateSilkflies(GameObject[] flies)
    {
        Flies = flies;
    }

    public override void OnEnter()
    {
        foreach (var f in Flies)
        {
            f.transform.GetChild(0).gameObject.SetActive(true);
            f.GetComponent<PlayMakerFSM>().enabled = true;
        }
        Finish();
    }

}

public class PhantomSingCute : FsmStateAction
{

    public RandomAudioClipTable.ProbabilityAudioClip[] allClips = null!;
    public AudioSource player;
    public RandomAudioClipTable table;
    public GameObject hornet;

    private int clipTotal;
    private int cur;

    /// <summary>
    /// Basic action for playing clips sequentially within a state.
    /// </summary>
    /// <param name="singClips"></param>
    /// <param name="toPlay"></param>
    public PhantomSingCute(RandomAudioClipTable singClips, AudioSource toPlay)
    {
        allClips = singClips.clips;
        player = toPlay;
        table = singClips;
    }

    /// <summary>
    /// Overload that changes volume based on hero Y position. Meant for the Exhaust Organ, but could be applied elsewhere with some tinkering.
    /// </summary>
    /// <param name="singClips"></param>
    /// <param name="toPlay"></param>
    public PhantomSingCute(RandomAudioClipTable singClips, AudioSource toPlay, GameObject hero)
    {
        allClips = singClips.clips;
        player = toPlay;
        table = singClips;
        hornet = hero;
    }

    public override void OnEnter()
    {
        cur = 0;
        clipTotal = allClips.Length;
        player.enabled = true;

    }
   
    public override void OnUpdate()
    {
        if(player.isPlaying == false)
        {
            var clip = allClips[cur].Clip;
            player.clip = clip;
            player.Play(0.85);
            cur += 1;
            if(cur == clipTotal) { cur = 0; }

        }
        if (hornet != null)
        {
            float yDiff = Mathf.Abs(player.gameObject.transform.position.y - hornet.transform.position.y);
            yDiff = yDiff/100f;
            if(yDiff > 1) { yDiff = 1; }
            player.volume = Mathf.Abs(0.9f - yDiff);
        }
    }

    public override void OnExit()
    {
        player.enabled = false;
        Finish();
    }

}