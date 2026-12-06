using System;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.UI;

namespace PixelPerfect
{
  public unsafe class UIStateHelper
  {
    private static bool _failureLogged;

    // 改版後 UIState 位址解不到時 Instance() 會擲例外；當成「未拔刀」（勾了拔刀條件的圖形不畫），其他圖形照畫。
    public static bool IsWeaponUnsheathed(IPluginLog log)
    {
      try
      {
        var state = UIState.Instance();
        return state != null && state->WeaponState.IsUnsheathed;
      }
      catch (Exception ex)
      {
        if (!_failureLogged)
        {
          _failureLogged = true;
          log.Information(ex, "Could not read the weapon state; doodles that require an unsheathed weapon are hidden");
        }

        return false;
      }
    }
  }
}
