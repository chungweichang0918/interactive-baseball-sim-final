namespace Baseball.WinForms.Game;

public enum GameMode
{
    // Space 揮棒、Enter 不揮棒，結果由揮棒時機與 PitchSimulator 產生。
    Interactive,
    // 數字鍵直接指定事件，用來現場重現保送、三振等規則。
    RuleDemo
}
