using System;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 沙盘会战商业音频导演：只消费防窥 CampaignSnapshot 与 CampaignEventDto，严守联机不泄密边界。
    public sealed class PvpAudioDirector
    {
        private float lastOwnCampHp = -1f;
        private bool terminalPlayed;

        public void Reset()
        {
            lastOwnCampHp = -1f;
            terminalPlayed = false;
        }

        public void OnEnterMenu()
        {
            Reset();
            GameAudio.ShowMenu();
        }

        public void OnUiClick() { GameAudio.Button(); }
        public void OnUiReject() { GameAudio.Reject(); }

        public void OnPhaseEntered(CampaignPhase phase, bool localWon)
        {
            if (phase == CampaignPhase.Lobby)
            {
                OnEnterMenu();
                return;
            }
            if (phase == CampaignPhase.OpeningPrep)
            {
                Reset();
                GameAudio.BeginBattle("chibi");
                GameAudio.SyncPvpMusic(true, false, false, false);
                return;
            }
            if (phase == CampaignPhase.Battle)
            {
                terminalPlayed = false;
                GameAudio.SyncPvpMusic(false, false, false, false);
                GameAudio.PlayPvpCue("wave.start", true, 0.25f, 0.90f);
                return;
            }
            if (phase == CampaignPhase.MatchResult && !terminalPlayed)
            {
                terminalPlayed = true;
                GameAudio.SyncPvpMusic(false, false, true, localWon);
            }
        }

        public void SyncSnapshot(CampaignSnapshot snap, bool localWon)
        {
            if (snap == null) return;
            if (snap.Phase == CampaignPhase.MatchResult)
            {
                if (!terminalPlayed)
                {
                    terminalPlayed = true;
                    GameAudio.SyncPvpMusic(false, false, true, localWon);
                }
                return;
            }

            bool isPrep = snap.Phase == CampaignPhase.OpeningPrep;
            bool tense = snap.Act == CampaignAct.Act3Showdown;
            float ownHp = snap.ViewerSide == CampaignSide.West ? snap.WestCampHealth : snap.EastCampHealth;
            if (snap.Phase == CampaignPhase.Battle && lastOwnCampHp >= 0f && ownHp < lastOwnCampHp - 0.1f)
            {
                GameAudio.PlayPvpCue("castle.leak", true, 0.45f, 0.95f);
                tense = true;
            }
            lastOwnCampHp = ownHp;

            GameAudio.SyncPvpMusic(isPrep, tense, false, false);
        }

        public void OnVisibleEvent(CampaignEventDto ev)
        {
            if (ev == null || string.IsNullOrEmpty(ev.Kind)) return;
            switch (ev.Kind)
            {
                case "duel_start":
                    GameAudio.PlayPvpCue("boss.warning", true, 1.2f, 0.94f);
                    break;
                case "duel_win":
                    GameAudio.PlayV2CritHit(true);
                    if (!string.IsNullOrEmpty(ev.HeroId))
                        GameAudio.PlayHeroUltVoice(ev.HeroId, 90, false);
                    break;
                case "ambush_auto":
                case "ambush_manual":
                    GameAudio.PlayV2CritHit(true);
                    if (!string.IsNullOrEmpty(ev.HeroId))
                        GameAudio.PlayHeroUltVoice(ev.HeroId, 90, false);
                    break;
                case "ambush_spotted":
                case "decoy_exposed":
                    GameAudio.PlayPvpCue("faction.combo", true, 0.25f, 0.88f);
                    break;
                case "supply_cut":
                case "convoy_raided":
                    GameAudio.PlayPvpCue("castle.leak", true, 0.40f, 0.95f);
                    break;
                case "outpost_captured":
                case "outpost_upgraded":
                    GameAudio.PlayAwaken();
                    break;
                case "stratagem_cast":
                    GameAudio.PlayPvpCue("boss.warning", true, 0.55f, 1.0f);
                    break;
                case "squad_routed":
                    GameAudio.PlayV2CritHit(false);
                    break;
            }
        }

        public void OnLocalCommandResult(CampaignCommand cmd, PvpCommandResult res)
        {
            if (cmd == null) return;
            if (res == null || !res.Ok)
            {
                GameAudio.Reject();
                return;
            }

            switch (cmd.Kind)
            {
                case CampaignCommandKind.DeploySquad:
                    GameAudio.PlayPvpCue("action.recruit", false, 0.06f, 0.88f);
                    if (!string.IsNullOrEmpty(cmd.HeroId))
                        GameAudio.PlayHeroVoicePreview(cmd.HeroId);
                    break;
                case CampaignCommandKind.UpgradeOutpost:
                    GameAudio.PlayAwaken();
                    break;
                case CampaignCommandKind.ManualAmbushStrike:
                    GameAudio.PlayV2CritHit(true);
                    break;
                case CampaignCommandKind.IssueSquadOrder:
                case CampaignCommandKind.DispatchAuxUnit:
                    GameAudio.PlayPvpCue("action.recruit", false, 0.08f, 0.78f);
                    break;
                default:
                    GameAudio.Button();
                    break;
            }
        }
    }
}
