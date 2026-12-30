using System;
using System.Collections.Generic;
using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        // 只调度表现。既不回写战斗时间，也不按预计伤害补算命中。
        private sealed class Contact
        {
            public int Hero, Enemy, Route, Order, CenterEnemy;
            public bool Main, Released, Last, Redirect;
            public float Fire, Land, Direction;
            public Vector2 Home, Target;
            public BattleEvent Damage;
            public V2SpriteFx Trail;
            public float TrailTime;
        }

        private readonly List<Contact> contacts = new List<Contact>(32);
        private readonly float[] fireAt = new float[EndlessRoster.MaxPool], lastFire = new float[EndlessRoster.MaxPool];
        private readonly int[] special = new int[EndlessRoster.MaxPool];
        private readonly Vector2[] attackHome = new Vector2[EndlessRoster.MaxPool];

        private bool UsesContact(int h)
        {
            return poses[h,0] || (h == 0 && AwakeningIndex(h,draft.Awaken[h]) >= 0);
        }

        private void ResetStrikes()
        {
            contacts.Clear();
            Array.Clear(impactSpots,0,impactSpots.Length);
            impactCursor = 0;
            steedStart = -10;
            Array.Clear(veilPulse,0,veilPulse.Length);
            Array.Clear(nextEmber,0,nextEmber.Length);
            for (int h = 0; h < special.Length; h++)
            {
                special[h] = 0;
                fireAt[h] = lastFire[h] = -10;
                if ((h == 0 || poses[h,0]) && officers[h]) castAt[h] = -10;
            }
        }

        private void StartStrike(int h, BattleEvent ev, int route)
        {
            Vector2 home = Spot(ev.Position), target = Spot(ev.Target);
            if (target.x != home.x) face[h] = Mathf.Sign(target.x - home.x);
            // 同一击附带绝技时只展示当前兵器的一次出手，普攻的命中与跳字继续保留。
            if (route > 0 && JiangdongWeapon(h) && castAt[h] == playTime)
                foreach (Contact pending in contacts)
                    if (pending.Hero == h && pending.Route == 0 && !pending.Released && pending.Fire >= fireAt[h])
                        pending.Main = false;
            castAt[h] = playTime;
            attackHome[h] = home;
            special[h] = route;
            if (h == 1 && route == 2 && !originalLook[h]) StartSteed();
            fireAt[h] = lastFire[h] = playTime + (h == 0 ? (route == 0 ? .04f : .125f) : h == 1 ? .076f : h == 5 ? .143f : h == 7 ? .17f : BranchWindup(h)) / Mathf.Sqrt(V2SpeedFactor);
            TriggerV2Stance(h,home,target);
        }

        private void QueueContact(int h, BattleEvent ev, int route, bool main, int sequence = -1)
        {
            float rate = Mathf.Sqrt(V2SpeedFactor);
            int n = sequence >= 0 ? sequence : route == 0 ? 0 : (int)ev.Amount;
            float spacing = h == 0 ? .121f : h == 1 ? (route == 2 ? .078f : .026f)
                : h == 5 ? (route == 2 ? .026f : .035f) : (route == 2 ? .156f : .023f);
            float travel = h == 0 ? (route == 0 ? .106f : .156f) : h == 1 ? .102f : h == 5 ? (route == 2 ? .192f : .154f) : .108f;
            if (HasBranch(h))
            {
                spacing = h==6 && route==1 ? .086f : h==14 && route==1 ? .042f : .024f;
                travel = h==8 || h==3 ? .116f : h==13 || h==6 ? .101f : .15f;
            }
            float fire = fireAt[h] + spacing * n / rate;
            if ((route == 2 && (h == 1 || h == 7)) || (h == 14 && route == 1))
                lastFire[h] = Mathf.Max(lastFire[h], fire);
            bool redirect = false;
            if (route != 0 && n > 0)
                for (int j = contacts.Count-1; j >= 0; j--)
                    if (contacts[j].Hero == h && contacts[j].Route == route)
                    {
                        contacts[j].Last = false;
                        redirect = h == 1 && route == 2 && contacts[j].Enemy != ev.TargetEnemyId;
                        break;
                    }
            contacts.Add(new Contact {
                Hero=h, Enemy=ev.TargetEnemyId, Route=route, Order=n, Main=main, Last=true, Redirect=redirect,
                Home=attackHome[h], Target=Spot(ev.Target), Direction=face[h],
                Fire=fire, Land=fire + travel / rate, Damage=ev.Kind == "hit" ? ev : null
            });
        }

        private bool ScheduleHit(BattleEvent ev)
        {
            int h = EndlessRoster.IndexOf(ev.HeroId);
            if (h < 0 || !UsesContact(h) || (castAt[h] != playTime && !BeforeBranchImpact(h,ev.ActionKey))) return false;
            string key = ev.ActionKey ?? "";
            string prefix = HasBranch(h) ? BranchKeys[h] : h == 0 ? "v2.guan." : h == 1 ? "v2.zhao." : h == 5 ? "v2.huang." : "v2.dian.";
            if (key != "v2.rc7.pierce_leftover" && !key.StartsWith(prefix,StringComparison.Ordinal)) return false;
            if (HasBranch(h) && (key.Contains("ult_") || key=="v2.liao.deep_second"))
                return ScheduleBranchHit(h,ev);
            bool ult = key.Contains("ult_") || key == "v2.zhao.last_armor";
            for (int j = contacts.Count-1; j >= 0; j--)
            {
                Contact c = contacts[j];
                if (c.Hero == h && c.Enemy == ev.TargetEnemyId && c.Damage == null &&
                    (c.Route != 0) == ult && c.Fire >= fireAt[h])
                {
                    c.Damage = ev;
                    return true;
                }
            }
            // 同一出手的穿透余伤和副段与该敌人最后一次接触同时呈现。
            float arrival = 0;
            for (int j = contacts.Count-1; j >= 0; j--)
            {
                Contact c = contacts[j];
                if (c.Hero != h || c.Fire < fireAt[h] || !c.Main || (h == 0 && ult && c.Route == 0)) continue;
                arrival = c.Land;
                if (c.Enemy == ev.TargetEnemyId) break;
            }
            QueueContact(h,ev,0,false);
            if (arrival > 0) contacts[contacts.Count-1].Land = arrival;
            return true;
        }

        private void DrawStrike(int h, Vector2 home, RectTransform rt)
        {
            int route = originalLook[h] ? 0 : draft.Awaken[h];
            int k = 0;
            float t = playTime-fireAt[h], end = playTime-lastFire[h];
            // 江东三将的枪、刀、弩在首次命中前保持发力姿势。连珠按最后一发收势。
            float hold = h == 7 ? .14f : .106f;
            if (JiangdongWeapon(h))
                hold = (h == 13 ? .151f : .195f) / Mathf.Sqrt(V2SpeedFactor);
            if (t < 0) k = 1;
            else if (end < hold)
            {
                k = 2;
                if (end < 0 && special[h] == 2 && h != 5)
                {
                    float gap = (h == 7 ? .156f : .078f) / Mathf.Sqrt(V2SpeedFactor);
                    if (Mathf.Repeat(t,gap) > gap * .53f) k = 1;
                }
            }
            else if (end < (JiangdongWeapon(h) ? hold + .112f : h == 7 ? .27f : .21f)) k = 3;
            Sprite body = poses[h,4*route+k];
            var image = officers[h];
            image.sprite = body;
            float scale = (h == 7 ? .55f : h == 1 ? .51f : .49f) * (route == 0 ? 1 : 1.084f);
            float displayWidth = h == 1 && route == 2 ? .383f * 1536 : scale * 1448;
            if (HasBranch(h))
            {
                float unit = h == 3 || h == 8 ? .905f : JiangdongWeapon(h) ? .94f : .86f;
                displayWidth = 1280 * unit * (route == 0 ? .945f : 1);
            }
            rt.sizeDelta = body.rect.size * (displayWidth / body.texture.width);
            Pivot(rt,sole[h,4*route+k],.022f);
            Position(rt,home);
            rt.localScale = new Vector3(face[h] > 0 ? -1 : 1,1,1);
            rt.localRotation = Quaternion.identity;
            if (h == 1) UpdateSteed(home,route);
        }

        private Vector2 ContactPoint(Contact c)
        {
            Troop s;
            if (!troops.TryGetValue(c.Enemy,out s)) return c.Target - new Vector2(0,34);
            var unit = s.Unit;
            return Spot(unit.Position) + new Vector2(0,(unit.Definition.IsBoss ? 0 : unit.V2LaneOffset) - s.Scale*.4f);
        }

        private void ReleaseStrike(Contact c, Vector2 at)
        {
            c.Released = true;
            if (!c.Main) return;
            int h = c.Hero, i = AwakeningIndex(h,c.Route);
            if (HasBranch(h)) { ReleaseBranch(c,at); return; }
            if (h == 0)
            {
                if (i >= 0) ReleaseGuan(c,i,at);
                else ReleaseGuanBasic(c,at);
                return;
            }
            float dir = c.Direction;
            bool ult = i >= 0, rain = i == 4, smash = i == 5;
            Vector2 from = c.Home + (h == 1 ? new Vector2(dir*104,-65)
                : h == 5 ? new Vector2(dir*72,-108) : new Vector2(dir*75,-26));
            Color white = new Color(1,1,1,ReduceFlash ? .58f : 1f);
            if (ult && c.Order == 0)
            {
                PulseAwakening(h,c.Route,false);
                // 翎光沿着枪尖、弓背或戟刃散出，避开脸部与脚下阵位。
                if (!ReduceFlash && i != ZhaoPursuit)
                {
                    Vector2 end = from + new Vector2(dir*(h==1 ? 5 : 2), rain ? -42 : h==7 ? -24 : -12);
                    SpawnV2DirectSpriteFx(weapons[i],from,end,56,56,.14f,new Color(1,1,1,.74f),.64f,.9f,0,0,true);
                }
            }
            if (rain) from = at + new Vector2(-dir*(45+12*(c.Order%3)), -186);
            if (smash) from = at + new Vector2(c.Order == 1 ? -44 : 42,-139);
            if (i == ZhaoPursuit)
            {
                // 只在真实转火时拉开一次斜线，后续连刺收回到同一落点。
                from = c.Home + new Vector2(dir*167,-87);
                if (!ReduceFlash && !originalLook[h])
                {
                    Vector2 scarf = c.Home + new Vector2(-dir*49,-103);
                    Vector2 tail = scarf + new Vector2(-dir*22, c.Order%2 == 0 ? -12 : 10);
                    SpawnV2DirectSpriteFx(veils[i],scarf,tail,97,23,.12f,
                        new Color(1,1,1,.78f),.7f,1.16f,0,0,false,Angle(scarf,tail));
                }
                if (c.Redirect && !ReduceFlash)
                {
                    Vector2 turn = from + new Vector2(dir*21,-42);
                    SpawnV2DirectSpriteFx(veils[i],from,turn,172,45,.12f,white,.5f,1,0,0,true);
                    from = turn;
                }
            }
            float width = !ult ? 94 : h == 1 ? (c.Route == 2 ? 133 : 177) : h == 5 ? (rain ? 125 : 194) : smash ? 183 : 146;
            if (i == ZhaoPursuit) width = c.Last ? 210 : 162;
            Sprite bolt = ult ? weapons[i] : LoadV2SignatureSprite(h,0);
            c.Trail = SpawnV2DirectSpriteFx(bolt,from,at,width,width,Mathf.Max(.05f,c.Land-playTime),white,
                .76f,1.08f,0,i == 1 ? 23 : 0,true);
            if (c.Trail != null) c.TrailTime = c.Trail.StartTime;
        }

        private void DrawContact(Contact c, Vector2 at, int i, bool heavy, bool accent)
        {
            int h = c.Hero;
            Color light = i < 0 ? V2HeroDamageTint(h) : RouteLight[i];
            float size = !c.Main ? 48 : heavy ? 172 : accent ? 128 : i == 4 ? 73 : 93;
            Color tint = Color.Lerp(Color.white,light,.56f);
            tint.a = ReduceFlash ? .52f : c.Main ? 1 : .65f;
            if (CoordinatedBattle)
            {
                size *= .77f;
                tint.a *= .85f;
            }
            if (i == ZhaoPursuit)
            {
                float length = c.Last && !ReduceFlash ? 188 : 108;
                float angle = c.Direction * (c.Order % 2 == 0 ? 27 : -27);
                SpawnV2DirectSpriteFx(pursuitGlint,at,at,length,length*.26f,.13f,tint,.68f,1.12f,0,0,false,angle);
                if (c.Last && !ReduceFlash)
                    SpawnV2DirectSpriteFx(pursuitGlint,at,at,147,38,.18f,Color.white,.63f,1.1f,0,0,false,-angle);
            }
            else if (h == 0)
            {
                if (i >= 0) GuanImpact(c,i,at);
                else if (c.Main)
                {
                    bool duel = draft.Awaken[0] == 2;
                    SpawnV2DirectSpriteFx(weapons[duel ? GuanDuel : GuanSweep],at,at,112,39,.14f,
                        new Color(1,1,1,ReduceFlash ? .44f : .78f),.64f,1.1f,0,0,false,duel ? -67 : 0);
                }
            }
            else if (!CoordinatedBattle || i < FirstBranch)
                SpawnV2DirectSpriteFx(LoadV2SignatureSprite(h,1),at,at,size,size,.18f,tint,
                .58f,1.16f,0,0,false,c.Order*41);
            if (i >= FirstBranch && c.Main) BranchImpact(c,i,at);
            else if (h != 0 && i < FirstBranch && accent && i != ZhaoPursuit && !ReduceFlash)
            {
                if (h == 7)
                {
                    shake = Mathf.Max(shake,heavy ? .14f : .074f);
                    SpawnV2GroundRing(at+new Vector2(0,30),heavy ? 194 : 148,62,.24f,light,.36f,1.17f);
                    float width = CoordinatedBattle ? 96 : 146;
                    SpawnV2DirectSpriteFx(veils[i],at+new Vector2(0,14),at-new Vector2(0,15),width,width,CoordinatedBattle ? .17f : .28f,
                        new Color(1,1,1,.84f),.6f,1.19f,heavy ? 32 : 62);
                }
                if (!CoordinatedBattle && (h == 5 || h == 1))
                    for (int k = -1; k <= 1; k++)
                    {
                        Vector2 to = at+new Vector2(c.Direction*(48+18*(k+1)),k*(h==1 ? 27 : 45)-16);
                        SpawnV2DirectSpriteFx(weapons[i],at,to,68,68,.21f,tint,.62f,.12f,0,0,true);
                    }
            }
        }

        private void StrikeImpact(Contact c, Vector2 at)
        {
            int h = c.Hero, i = AwakeningIndex(h,c.Route);
            Weight weight = StrikeWeight(c);
            bool heavy = weight == Weight.Heavy;
            bool accent = c.Main && i >= 0 && (c.Order == 0 || heavy);
            if (ClaimImpact(at,weight))
            {
                if (CoordinatedBattle && !c.Main)
                {
                    if (!ReduceFlash)
                        SpawnV2DirectSpriteFx(LoadV2SignatureSprite(h,1),at,at+new Vector2(6*c.Direction,-7),
                            37,29,.105f,new Color(1,1,1,.56f),.48f,1);
                }
                else DrawContact(c,at,i,heavy,accent);
            }
            BattleEvent hit = c.Damage;
            if (hit != null)
            {
                bool execute = hit.Text == "斩杀";
                if (hit.CritTier > 0 || heavy) GameAudio.PlayV2CritHit(heavy || hit.CritTier > 1 || execute);
                RenderV2DamageNumber(at+new Vector2(0,30),hit.ActualDamage,hit.CritTier,execute,h,c.Enemy);
            }
            Troop s;
            if (troops.TryGetValue(c.Enemy,out s))
                ReactToStrike(s,c.CenterEnemy != 0 && !c.Main ? Weight.Solid : weight,c.Direction,h);
        }

        private void AdvanceStrikes()
        {
            for (int j = 0; j < contacts.Count; j++)
            {
                Contact c = contacts[j];
                if (playTime < c.Fire) continue;
                Vector2 at = ContactPoint(c);
                if (!c.Released)
                {
                    ReleaseStrike(c,at);
                    if (c.Trail != null) c.Trail.IsMissile = true;
                }
                if (c.Trail != null && c.Trail.Active && c.Trail.StartTime == c.TrailTime)
                    c.Trail.End = at;
                if (playTime < c.Land) continue;
                StrikeImpact(c,at);
                contacts.RemoveAt(j--);
            }
        }

        private float PendingDamage(int enemy)
        {
            float total = 0;
            for (int j = 0; j < contacts.Count; j++)
                if (contacts[j].Enemy == enemy && contacts[j].Damage != null) total += contacts[j].Damage.ActualDamage;
            return total;
        }
    }
}
