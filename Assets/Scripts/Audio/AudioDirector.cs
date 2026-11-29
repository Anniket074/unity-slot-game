using System.Collections;
using SlotGame.Machine;
using UnityEngine;

namespace SlotGame.Audio
{
    /// <summary>
    /// Turns game events into sound. Lives outside the view so presentation logic stays
    /// free of audio decisions, and outside the machine so the rules stay silent.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        [SerializeField] private AudioService audioService;
        [SerializeField] private SlotMachine machine;
        [SerializeField] private Reel[] reels = new Reel[0];

        public void Configure(AudioService service, SlotMachine slotMachine, Reel[] reelSet)
        {
            audioService = service;
            machine = slotMachine;
            reels = reelSet;
        }

        private void OnEnable()
        {
            if (audioService == null || machine == null)
            {
                return;
            }

            machine.SpinStarted += HandleSpinStarted;
            machine.SpinResolved += HandleSpinResolved;
            machine.GambleResolved += HandleGambleResolved;
            machine.WinCollected += HandleWinCollected;

            foreach (Reel reel in reels)
            {
                if (reel == null)
                {
                    continue;
                }

                reel.SymbolPassed += HandleSymbolPassed;
                reel.Stopped += HandleReelStopped;
            }
        }

        private void OnDisable()
        {
            if (audioService == null || machine == null)
            {
                return;
            }

            machine.SpinStarted -= HandleSpinStarted;
            machine.SpinResolved -= HandleSpinResolved;
            machine.GambleResolved -= HandleGambleResolved;
            machine.WinCollected -= HandleWinCollected;

            foreach (Reel reel in reels)
            {
                if (reel == null)
                {
                    continue;
                }

                reel.SymbolPassed -= HandleSymbolPassed;
                reel.Stopped -= HandleReelStopped;
            }
        }

        private void HandleSpinStarted()
        {
            audioService.EnsureStarted();
            audioService.Play(Sfx.Spin, 0.55f);
            audioService.SetDuck(0.45f);
        }

        /// <summary>One click per symbol crossing the window; the rate follows the reel automatically.</summary>
        private void HandleSymbolPassed(Reel reel)
        {
            audioService.Play(Sfx.Tick, 0.14f, Random.Range(0.93f, 1.07f));
        }

        private void HandleReelStopped(Reel reel)
        {
            audioService.Play(Sfx.Stop, 0.45f, Random.Range(0.95f, 1.05f));
        }

        private void HandleSpinResolved(SpinOutcome outcome)
        {
            audioService.SetDuck(1f);

            if (outcome.TotalWin <= 0)
            {
                return;
            }

            Sfx choice;
            if (outcome.IsMegaWin)
            {
                choice = Sfx.WinBig;
            }
            else if (outcome.TotalWin >= machine.CurrentBet * 10)
            {
                choice = Sfx.WinMedium;
            }
            else
            {
                choice = Sfx.WinSmall;
            }

            audioService.Play(choice, 0.75f);
        }

        private void HandleGambleResolved(bool won, int amount)
        {
            audioService.Play(won ? Sfx.GambleWin : Sfx.GambleLose, 0.8f);
        }

        private void HandleWinCollected(int amount)
        {
            // Coins land when the money reaches the balance - both on a manual collect and
            // when autoplay banks a win on the player's behalf.
            audioService.Play(Sfx.Collect, 0.75f, Random.Range(0.97f, 1.03f));

            if (amount >= machine.CurrentBet * 10)
            {
                StartCoroutine(SecondCoinShower());
            }
        }

        private IEnumerator SecondCoinShower()
        {
            yield return new WaitForSeconds(0.17f);
            audioService.Play(Sfx.Collect, 0.5f, Random.Range(1.02f, 1.08f));
        }
    }
}
