namespace Game;

public interface IFixedUpdateable {
    float FixedUpdateOrder => (float)UpdateOrder.Default;

    void UpdateFixed(float dt);
}
