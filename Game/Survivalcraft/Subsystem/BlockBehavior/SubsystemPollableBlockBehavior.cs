namespace Game {
    public abstract class SubsystemPollableBlockBehavior : SubsystemBlockBehavior {
        public abstract void OnPoll(long value, int x, int y, int z, int pollPass);
    }
}