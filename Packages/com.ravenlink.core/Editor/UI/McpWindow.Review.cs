using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RavenLink
{
    public sealed partial class McpWindow
    {
        const int ListedChanges = 8;

        void DrawReviewCard()
        {
            var pending = McpReview.Pending;
            BeginCard(pending ? styleFullCard : styleCard);
            var hint = pending ? "Accept or reject before turning this off." : "Scene changes wait for your Accept or Reject.";
            var wanted = Switch(McpSettings.ReviewChanges, "eye", "Review AI changes", hint);
            if (!pending && wanted != McpSettings.ReviewChanges) McpSettings.ReviewChanges = wanted;
            if (pending) DrawPendingChanges();
            else if (McpReview.LastDecision.Length > 0) GUILayout.Label("Last review: " + McpReview.LastDecision, styleDim);
            EndCard();
        }

        void DrawPendingChanges()
        {
            Separator();
            GUILayout.Space(8);
            var changes = McpReview.Changes;
            foreach (var change in changes.Take(ListedChanges)) DrawChangeRow(change);
            if (changes.Count > ListedChanges) GUILayout.Label("and " + (changes.Count - ListedChanges) + " more", styleDim);
            GUILayout.Space(8);
            var playing = McpReview.Playing;
            GUILayout.BeginHorizontal();
            GUI.enabled = !playing;
            if (IconButton("x-circle-fill", "Reject", styleButtonDanger, Bad, Text, 30f, 110f)) ReviewDrawer.AskToReject();
            GUILayout.Space(6);
            if (IconButton("check2-circle", "Accept", styleButtonPrimary, Color.white, Color.white, 30f, 110f)) McpReview.Accept();
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
            GUILayout.Label(playing ? "Stop Play Mode to decide." : "The changes are already in the scene, unsaved by the AI. Reject puts the scene back.", styleDim);
        }

        void DrawChangeRow(ReviewChange change)
        {
            var created = change.Kind == ReviewKind.Created;
            var deleted = change.Kind == ReviewKind.Deleted;
            var icon = created ? "stars" : deleted ? "x-circle-fill" : "crosshair";
            var tint = created ? Good : deleted ? Bad : Warn;
            var label = (created ? "New: " : deleted ? "Deleted: " : "Changed: ") + change.Name;
            IconLabel(icon, label, styleBody, tint, 13f);
            GUILayout.Space(2);
        }
    }
}
