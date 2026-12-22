using LadderMod.Roles;
using MiraAPI.GameEnd;
using MiraAPI.Translation;
using MiraAPI.Utilities;
using UnityEngine;

namespace LadderMod.GameOver;

public class JesterGameOver : CustomGameOver
{
    private static readonly Color JesterColor = new Color32(236, 98, 165, 255);

    public override bool VerifyCondition(PlayerControl playerControl, NetworkedPlayerInfo[] winners)
    {
        return winners is [{ Role: JesterRole }];
    }

    public override void AfterEndGameSetup(EndGameManager endGameManager)
    {
        endGameManager.WinText.text = "LadderMod.GameOver.JesterWin".Translate();
        endGameManager.WinText.color = JesterColor;
        endGameManager.BackgroundBar.material.SetColor(ShaderID.Color, JesterColor);
    }
}
