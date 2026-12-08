using System.Collections.Generic;
using DigiCore;
using UnityEngine;

/// <summary>
/// 플레이어 데이터: 저장된 덱 목록. (로컬 PlayerPrefs. 온라인에서는 서버 저장으로 교체)
/// Owned()는 카드 보유 장수 — 지금은 전부 4장 보유로 취급하며, 뽑기 시스템을 붙이면 여기만 바꾸면 덱 빌더에 반영된다.
/// </summary>
public static class PlayerProfile
{
    const string DecksKey = "profile.decks", SelectedKey = "profile.selected";
    public static List<DeckList> Decks = new List<DeckList>();
    public static int Selected;
    static bool loaded;

    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        Decks = DeckList.ParseAll(PlayerPrefs.GetString(DecksKey, ""));
        if (Decks.Count == 0) { Decks.Add(CardDatabase.SampleRed()); Decks.Add(CardDatabase.SampleBlue()); Save(); }
        Selected = Mathf.Clamp(PlayerPrefs.GetInt(SelectedKey, 0), 0, Decks.Count - 1);
    }

    public static void Save()
    {
        PlayerPrefs.SetString(DecksKey, DeckList.SerializeAll(Decks));
        PlayerPrefs.SetInt(SelectedKey, Selected);
        PlayerPrefs.Save();
    }

    public static int Owned(string id) { return 4; }

    /// <summary>AI 상대 덱: 내 덱과 색이 다른 샘플 덱</summary>
    public static DeckList Opponent(DeckList mine)
    {
        int blue = 0, red = 0;
        foreach (var kv in mine.Cards)
        {
            var c = CardDatabase.ById(kv.Key);
            if (c == null) continue;
            if ((c.Colors & CardColor.Blue) != 0) blue += kv.Value;
            if ((c.Colors & CardColor.Red) != 0) red += kv.Value;
        }
        return blue > red ? CardDatabase.SampleRed() : CardDatabase.SampleBlue();
    }
}
