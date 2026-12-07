namespace LookoutTower
{
    /// <summary>
    /// Anything the player can poke: doors, the trapdoor, windows, the fire finder sight.
    /// The desktop explorer calls Interact(); a VR interactor can call the same method later.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Short verb phrase shown on screen, e.g. "Open trapdoor".</summary>
        string Prompt { get; }

        void Interact();
    }

    /// <summary>
    /// An <see cref="IInteractable"/> that shows when a VR controller points at it (<see cref="XRInteractBridge"/>),
    /// so the player can see what pulling the trigger will use.
    /// </summary>
    public interface IAimTarget
    {
        void SetAimed(bool aimed);

        /// <summary>False when the thing already says what the trigger does (a reply row's own text): no prompt label.</summary>
        bool ShowsPrompt { get; }
    }
}
