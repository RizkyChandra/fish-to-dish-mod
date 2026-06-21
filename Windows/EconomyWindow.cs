using System.Numerics;
using UnityEngine;
using FishToDishMods.Core;

namespace FishToDishMods.Windows
{
    /// <summary>
    /// Money is LGame.Gamer.TotalMoney (System.Numerics.BigInteger). Confirmed methods:
    ///   UniTask SetTotalMoney(BigInteger value, bool isAsyncToView)
    ///   UniTask AddTotalMoney(BigInteger addValue, int addPer, bool isAsyncToView)
    ///   void    CallRefreshTotalMoney()
    ///   static BigInteger _moneyMaxValue / prop BigInteger MoneyMaxValue
    /// </summary>
    public class EconomyWindow : IModWindow
    {
        public string Title => "Economy";
        public bool Visible { get; set; }
        public Rect DefaultRect => new Rect(20f, 70f, 290f, 220f);

        /// <summary>Read by EconomyPatches.FreezePrefix.</summary>
        public static bool FreezeMoney;

        private string _amount = "1000000";
        private string _status = "";

        public void OnUpdate() { }

        public void DrawContents()
        {
            Gui.Header("Money (BigInteger)");
            _amount = Gui.LabeledField("Amount", _amount);
            GUILayout.BeginHorizontal();
            Gui.Button("Set", SetMoney, ref _status);
            Gui.Button("Add", AddMoney, ref _status);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            Gui.Button("+1M", () => Add(1_000_000), ref _status);
            Gui.Button("+1B", () => Add(1_000_000_000L), ref _status);
            Gui.Button("+1e15", () => Add(BigInteger.Pow(10, 15)), ref _status);
            GUILayout.EndHorizontal();

            bool freeze = Gui.Toggle("Freeze money (spending is free)", FreezeMoney);
            if (freeze != FreezeMoney) { FreezeMoney = freeze; _status = "Freeze " + (freeze ? "ON" : "OFF"); }

            Gui.Button("Max wallet cap", MaxWallet, ref _status);

            GUILayout.Space(4f);
            Gui.Status(CurrentMoneyLabel());
            Gui.Status(_status);
            Gui.Status("Accepts plain numbers or 1k / 1m / 1b / 1.5t / 1e12.");
        }

        // ---- actions (exact signatures) ------------------------------------

        private void SetMoney()
        {
            GameReflection.Invoke("SetTotalMoney", ParseAmount(), true);
            Refresh();
            _status = "money set";
        }

        private void AddMoney() { Add(ParseAmount()); }

        private void Add(BigInteger v)
        {
            GameReflection.Invoke("AddTotalMoney", v, 0, true); // (value, addPer, isAsyncToView)
            Refresh();
            _status = "added";
        }

        private void MaxWallet()
        {
            var huge = BigInteger.Pow(10, 30);
            if (GameReflection.TrySetField("_moneyMaxValue", huge) ||
                GameReflection.TrySetProperty("MoneyMaxValue", huge))
            { _status = "wallet cap maxed"; Refresh(); }
            else _status = "no money-cap member found";
        }

        private BigInteger ParseAmount() => BigIntHelper.ParseUserAmount(_amount);

        private static void Refresh() => GameReflection.TryInvoke("CallRefreshTotalMoney", out _);

        private string CurrentMoneyLabel()
        {
            if (GameReflection.TryGetProperty("TotalMoneyStr", out var s) && s != null) return "Money: " + s;
            if (GameReflection.TryGetProperty("TotalMoney", out var m) && m != null) return "Money: " + m;
            return "";
        }
    }
}
