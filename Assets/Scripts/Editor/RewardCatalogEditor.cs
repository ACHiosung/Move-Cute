using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MoveCute.EditorTools
{
    /// <summary>보상 후보 목록 에셋의 [목록 채우기] 버튼. 메뉴 MoveCute > Rewards > 후보 목록 채우기로도 부른다.</summary>
    [CustomEditor(typeof(RewardCatalog))]
    public class RewardCatalogEditor : Editor
    {
        const string AssetPath = "Assets/Resources/" + RewardCatalog.ResourceName + ".asset";
        const string CardsFolder = "Assets/Data/Cards", RelicsFolder = "Assets/Data/Relics";

        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("카드·유물 에셋을 추가하거나 지우면, 또는 카드 희귀도를 기본으로/기본에서 바꾸면 다시 누르세요.", MessageType.Info);
            if (GUILayout.Button("목록 채우기 (카드·유물 폴더에서)")) Refill();
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        /// <summary>카드·유물 폴더를 읽어 목록을 다시 채운다. 에셋이 없으면 만든다.</summary>
        [MenuItem("MoveCute/Rewards/후보 목록 채우기")]
        public static void Refill()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<RewardCatalog>(AssetPath);
            if (catalog == null)
            {
                catalog = CreateInstance<RewardCatalog>();
                AssetDatabase.CreateAsset(catalog, AssetPath);
            }
            Undo.RecordObject(catalog, "보상 후보 목록 채우기");
            catalog.cards = Find<CardData>(CardsFolder).Where(card => card.rarity != Rarity.Basic).ToList();
            catalog.relics = Find<RelicData>(RelicsFolder);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
            Debug.Log($"[Rewards] 후보 목록: 카드 {catalog.cards.Count}장, 유물 {catalog.relics.Count}개", catalog);
        }

        /// <summary>폴더 아래 에셋 (_Test 폴더 제외). 경로 순이라 다시 채워도 순서가 같다.</summary>
        static List<T> Find<T>(string folder) where T : ScriptableObject =>
            AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !path.Contains("/_Test/"))
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<T>)
                .Where(asset => asset != null)
                .ToList();
    }
}
