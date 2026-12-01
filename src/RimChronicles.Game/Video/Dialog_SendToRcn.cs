using System.Text.Json.Nodes;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimChronicles.Game.Video;

/// <summary>
/// Send to RCN (video plan V11, path C): the hosting terms (Video/TERMS.txt, consent version 1), the player's credit
/// name, channel and reply email, and the three consent ticks. Sending exports the package with a filled-in
/// <c>submission.json</c> and zips it for email. Nothing is sent from the game. UI code, so Unity stub types are allowed.
/// </summary>
public sealed class Dialog_SendToRcn : Window
{
    private readonly RimChroniclesGameComponent _component;
    private readonly string _terms;
    private string _name = "Anonymous";
    private string _channel = "";
    private string _email = "";
    private string _notes = "";
    private bool _agree;
    private bool _age;
    private bool _own;
    private Vector2 _scroll;

    public Dialog_SendToRcn(RimChroniclesGameComponent component)
    {
        _component = component;
        var path = Path.Combine(RimChroniclesMod.VideoRoot ?? "", "TERMS.txt");
        _terms = File.Exists(path) ? File.ReadAllText(path) : "The hosting terms (TERMS.txt) are missing from the mod's Video folder.";
        doCloseX = true;
        forcePause = true;
        absorbInputAroundWindow = true;
    }

    public override Vector2 InitialSize => new(760f, 860f);

    /// <summary>A reply address that looks like one: something@something.something.</summary>
    public static bool LooksLikeEmail(string email)
    {
        var at = email.IndexOf('@');
        return at > 0 && email.IndexOf('.', at) > at + 1 && !email.EndsWith('.') && !email.Contains(' ');
    }

    public override void DoWindowContents(Rect inRect)
    {
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 34f), "Send to Rim Chronicles News");
        Text.Font = GameFont.Small;

        var termsRect = new Rect(inRect.x, inRect.y + 40f, inRect.width, 330f);
        var height = Text.CalcHeight(_terms, termsRect.width - 20f);
        Widgets.DrawBoxSolid(termsRect, new Color(0.08f, 0.09f, 0.1f));
        Widgets.BeginScrollView(termsRect, ref _scroll, new Rect(0f, 0f, termsRect.width - 20f, height));
        Widgets.Label(new Rect(0f, 0f, termsRect.width - 20f, height), _terms);
        Widgets.EndScrollView();

        var list = new Listing_Standard();
        list.Begin(new Rect(inRect.x, termsRect.yMax + 12f, inRect.width, inRect.height - termsRect.height - 100f));
        _name = list.TextEntryLabeled("Credit me as  ", _name);
        _channel = list.TextEntryLabeled("My channel (optional)  ", _channel);
        _email = list.TextEntryLabeled("Reply email  ", _email);
        _notes = list.TextEntryLabeled("Notes for RCN (optional)  ", _notes, 2);
        list.Gap();
        list.CheckboxLabeled("I agree to the terms above", ref _agree);
        list.CheckboxLabeled("I'm 13 or older and old enough to agree where I live, or a parent or guardian agreed for me", ref _age);
        list.CheckboxLabeled("This is my own game, and I haven't added anything that isn't mine to share", ref _own);
        list.Gap();
        list.Label("The package holds the colony's story, and only what you type above about you. Nothing is sent from the game: you email the zip yourself.");
        list.End();

        var ready = _agree && _age && _own && LooksLikeEmail(_email.Trim()) && _name.Trim().Length > 0;
        var button = new Rect(inRect.xMax - 220f, inRect.yMax - 40f, 220f, 40f);
        if (!ready)
        {
            GUI.color = Color.gray;
        }

        if (Widgets.ButtonText(button, "Export and zip") && ready)
        {
            VideoExport.Run(_component, Submission());
            Close();
        }

        GUI.color = Color.white;
        if (!ready)
        {
            Widgets.Label(new Rect(inRect.x, inRect.yMax - 34f, inRect.width - 240f, 30f), "Tick all three and give a reply email to continue.");
        }
    }

    private JsonObject Submission()
    {
        var credit = new JsonObject { ["name"] = _name.Trim() };
        if (_channel.Trim().Length > 0)
        {
            credit["channel"] = _channel.Trim();
        }

        return new JsonObject
        {
            ["submission_version"] = 1,
            ["terms"] = "TERMS.txt, consent version 1",
            ["credit"] = credit,
            ["reply_to"] = _email.Trim(),
            ["notes"] = _notes.Trim(),
            ["consent"] = new JsonObject { ["consent_version"] = 1, ["agree_terms"] = _agree, ["age_ok"] = _age, ["own_game"] = _own },
        };
    }
}
