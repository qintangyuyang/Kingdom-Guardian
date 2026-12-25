#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using KingdomGuardian.Units;
using KingdomGuardian.Gameplay;
using KingdomGuardian.Control;
using KingdomGuardian.Navigation;
using Object=UnityEngine.Object;

public sealed class DustCheck : MonoBehaviour
{
    const string Anim="Assets/Animations/Particle FX/Dust_02";
    const string Dust="Assets/Prefabs/Particle FX/Dust_02.prefab";
    const string Units="Assets/Prefabs/Units";
    const string Warrior=Units+"/Red Units/Red Warrior.prefab";
    const string Key="KG.DustCheck";
    static void Require(bool condition,string msg){if(!condition)throw new Exception(msg);}
    static string[] Paths()=>AssetDatabase.FindAssets("t:Prefab",new[]{Units}).Select(AssetDatabase.GUIDToAssetPath).Where(path=>path.EndsWith(".prefab")).ToArray();
    static void Info(string msg)=>Debug.Log("[DustTest] "+msg);
    [MenuItem("Tools/Test Dust")]
    static void Launch()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().name!="SampleScene") return;
        var at=EditorApplication.timeSinceStartup+2.0;
        void Run()
        {
            if(EditorApplication.timeSinceStartup<at) return;
            EditorApplication.update-=Run;
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool(Key,true);
            EditorApplication.isPlaying=true;
        }
        EditorApplication.update+=Run;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if(!SessionState.GetBool(Key,false)) return;
        SessionState.EraseBool(Key);
        new GameObject("Dust check").AddComponent<DustCheck>();
    }
    IEnumerator Start()
    {
        Info("Play started");
        var test=Verify();
        while(true)
        {
            try {if(!test.MoveNext()){Info("Play PASS");break;}}
            catch(Exception e){Debug.LogError("[DustTest] Play FAIL "+e);break;}
            yield return test.Current;
        }
        Time.timeScale=1;
        EditorApplication.isPlaying=false;
    }
    static DustEffect Fx(UnitActor actor)=>actor.GetComponentInChildren<DustEffect>(true);
    static SpriteRenderer Visible(UnitActor actor)=>actor.transform.Find("Visual").GetComponent<SpriteRenderer>();
    static UnitActor[] Enemies()=>FindObjectsByType<UnitActor>(FindObjectsSortMode.None).Where(u=>u.Faction==UnitFaction.Enemy).ToArray();
    static void CheckActive(UnitActor actor,bool active)
    {
        Require(actor!=null,"Unit removed early");
        Require(Visible(actor).enabled==active,actor+" visibility "+active);
        Require(actor.Movement.enabled==active&&actor.Behaviour.enabled==active,actor+" logic "+active);
        Require(actor.GetComponent<Rigidbody2D>().simulated==active,actor+" physics "+active);
        var fx=Fx(actor);
        Require(fx.gameObject.activeInHierarchy!=active,actor+" fx "+active);
        if(!active)Require(fx.GetComponent<SpriteRenderer>().enabled && fx.GetComponent<SpriteRenderer>().sprite!=null,actor+" smoke renderer");
    }
    IEnumerator Verify()
    {
        yield return null;
        var director=WaveDirector.Instance;
        var area=GameObject.Find("Grid/EnemyBoth").GetComponent<Tilemap>();
        var spawner=director.GetComponent<EnemyWaveSpawner>();
        // 仅在这次 Play Mode 检查中使用固定阵容，避免依赖策划调整后的波次数据。
        var cfg=new SerializedObject(spawner);
        var waves=cfg.FindProperty("waves");
        waves.arraySize=4;
        for(int i=0;i<waves.arraySize;i++)
        {
            var groups=waves.GetArrayElementAtIndex(i).FindPropertyRelative("groups");
            groups.arraySize=1;
            var entry=groups.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("type").enumValueIndex=0;
            entry.FindPropertyRelative("count").intValue=i<2?1:3;
            entry.FindPropertyRelative("health").intValue=100;
        }
        cfg.ApplyModifiedPropertiesWithoutUndo();
        Require(director.CurrentWave==1&&director.Phase==WavePhase.Preparation&&Enemies().Length==0,"initial phase");
        var players=FindObjectsByType<UnitActor>(FindObjectsSortMode.None);
        Require(players.Length>0,"players");
        foreach(var p in players)CheckActive(p,true);
        var selection=FindObjectOfType<UnitSelection>();
        var friend=players.First(p=>p.Type==UnitType.Pawn);
        selection.Select(friend);
        Require(selection.Current==friend,"selection");
        int deaths=0;
        friend.Health.Died+=h=>deaths++;
        friend.Health.TakeDamage(100000);
        friend.Health.TakeDamage(10);
        Require(selection.Current==null&&deaths==1,"clear selection");
        CheckActive(friend,false);
        var start=Time.time;
        var seen=new HashSet<string>();
        while(friend!=null&&Time.time-start<1.5f)
        {
            if(Fx(friend).gameObject.activeSelf)seen.Add(Fx(friend).GetComponent<SpriteRenderer>().sprite.name);
            yield return null;
        }
        Require(friend==null&&Time.time-start>.5f&&seen.Count>1,"death clip timing "+seen.Count+" "+(Time.time-start));
        Info("Player death and selection PASS "+(Time.time-start)+"s "+seen.Count+" frames, "+players.Length+" initially visible");
        var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Anim+".anim");
        var keys=AnimationUtility.GetObjectReferenceCurve(clip,AnimationUtility.GetObjectReferenceCurveBindings(clip).Single());
        Require(!clip.isLooping&&keys.Length==10&&Mathf.Abs(clip.length-10f/15)<.001f,"clip");
        for(int i=0;i<keys.Length;i++)Require(keys[i].value.name=="Dust_02_"+i,"key "+i+" "+keys[i].value.name);
        var all=Paths().Select((path,i)=>Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path),new Vector3(40+3*i,40,0),Quaternion.identity).GetComponent<UnitActor>()).ToArray();
        Require(all.Length==9,"count");
        foreach(var u in all)CheckActive(u,u.Faction==UnitFaction.Player);
        var interrupted=all.First(u=>u.Faction==UnitFaction.Enemy);
        yield return new WaitForSeconds(.25f);
        interrupted.Health.SetHealth(-1);
        CheckActive(interrupted,false);
        yield return new WaitForSeconds(.5f);
        CheckActive(interrupted,false);
        Require(!interrupted.IsAlive&&!interrupted.IsSpawning,"interrupted");
        yield return new WaitForSeconds(.4f);
        Require(interrupted==null,"interrupted removal");
        foreach(var u in all)
        {
            if(u==null)continue;
            CheckActive(u,true);
            if(u.Type==UnitType.Monk)
            {
                var ser=new SerializedObject(u.Health);
                ser.FindProperty("currentHealth").floatValue=0;
                ser.ApplyModifiedPropertiesWithoutUndo();
            }
            else u.Health.SetHealth(-3);
        }
        yield return null;
        foreach(var u in all)if(u!=null)CheckActive(u,false);
        yield return new WaitForSeconds(1.1f);
        Require(all.All(u=>u==null),"all soldiers removed");
        Info("All 9 prefabs PASS, interrupted spawn, Inspector health and clip key order");
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Warrior).GetComponent<UnitActor>();
        var footprint=AgentFootprint.FromCollider(prefab.GetComponent<BoxCollider2D>(),prefab.transform);
        int painted=0,free=0;
        foreach(var cell in area.cellBounds.allPositionsWithin) if(area.HasTile(cell))
        {
            painted++;
            if(NavigationService.Map.IsFootprintClear(footprint,area.GetCellCenterWorld(cell)))free++;
        }
        Info("Area "+painted+" painted "+free+" walkable, wave "+director.CurrentWave+" remaining "+director.TimeRemaining);
        Require(painted==20&&free>1,"painted");
        // 隔离双方交战，确保第一波存活以验证跨波次增援。
        foreach(var player in players)if(player!=null)player.gameObject.SetActive(false);
        var timeout=Time.realtimeSinceStartup+65f;
        Time.timeScale=10;
        while(director.Phase==WavePhase.Preparation&&Time.realtimeSinceStartup<timeout)
        {
            Require(Enemies().Length==0,"preparation enemy");
            if(director.TimeRemaining<1.2f)Time.timeScale=1;
            yield return null;
        }
        Time.timeScale=1;
        Require(director.Phase==WavePhase.Combat&&Enemies().Length==1,"wave 1 count "+Enemies().Length);
        var one=Enemies().Single();
        var parent=GameObject.Find("EnemyParent").transform;
        Require(one.transform.parent==parent,"wave 1 parent");
        CheckActive(one,false);
        var firstPos=Fx(one).transform.position;
        Require(one.IsSpawning&&one.Type==UnitType.Warrior&&area.HasTile(area.WorldToCell(firstPos)),"wave 1 placement "+firstPos);
        start=Time.time;
        while(one.IsSpawning&&Time.time-start<1.5f)
        {
            CheckActive(one,false);
            yield return null;
        }
        CheckActive(one,true);
        Require(Time.time-start>.5f,"short spawn");
        Info("Wave 1 spawn after preparation PASS "+firstPos+" smoke "+(Time.time-start)+"s");
        // 恢复物理后的前几帧最容易发生从原点插值到出生位置的闪跳。
        var visual=Visible(one).transform;
        var revealed=Time.time;
        var until=revealed+0.15f;
        do
        {
            var maxTravel=(Time.time-revealed+Time.fixedDeltaTime)*one.Movement.MoveSpeed;
            Require(Vector3.Distance(visual.position,firstPos)<=maxTravel+.001f,"spawn drift "+visual.position+" vs "+firstPos);
            yield return null;
        }while(Time.time<until);
        Require(one.GetComponent<Rigidbody2D>().interpolation==RigidbodyInterpolation2D.Interpolate,"movement interpolation");
        Require(one.Behaviour.State==UnitState.AdvancingToCastle&&one.Movement.IsMoving,"enemy march");
        Time.timeScale=10;
        while(director.CurrentWave==1&&Time.realtimeSinceStartup<timeout)yield return null;
        Require(director.Phase==WavePhase.Preparation&&director.CurrentWave==2&&Enemies().Single()==one,"keep previous");
        Require(one.Behaviour.State==UnitState.AttackingCastle,"siege in preparation");
        while(director.Phase==WavePhase.Preparation&&Time.realtimeSinceStartup<timeout)yield return null;
        Time.timeScale=1;
        var two=Enemies().Single(u=>u!=one);
        var secondPos=two.transform.position;
        Require(one!=null&&Enemies().Length==2&&area.HasTile(area.WorldToCell(secondPos))&&area.WorldToCell(one.transform.position)!=area.WorldToCell(secondPos),"wave 2 placement");
        CheckActive(two,false);
        Info("Wave 2 reinforcement PASS "+firstPos+" "+secondPos);
        yield return new WaitForSeconds(.85f);
        CheckActive(two,true);
        two.Health.TakeDamage(99999);
        CheckActive(two,false);
        yield return new WaitForSeconds(1);
        Require(two==null&&one!=null,"enemy death");
        spawner.SpawnWave(3);
        spawner.SpawnWave(4);
        var group=Enemies();
        Require(group.All(u=>u.transform.parent==parent),"reinforcement parent");
        Require(group.Length==7&&group.Select(u=>area.WorldToCell(u.transform.position)).Distinct().Count()==7,"simultaneous locations count "+group.Length);
        foreach(var u in group)if(u!=one)CheckActive(u,false);
        yield return new WaitForSeconds(.9f);
        foreach(var u in group)CheckActive(u,true);
        Info("Enemy death and simultaneous unique cells PASS");
    }
}
#endif
