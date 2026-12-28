using System.Collections.Generic;
using System.Linq;

// 효과 설명문 (적 예고·타일 효과를 화면에 설명할 때). 문구는 Strings.csv에 둔다.
namespace MoveCute
{
    public static class EffectText
    {
        /// <summary>
        /// 타일 효과 발동 조건. Strings.csv의 trigger.&lt;이름 소문자&gt;.desc
        /// (기획 문서 색: 빨강 = TurnEndStanding, 노랑 = Pass, 파랑 = Arrive).
        /// </summary>
        public static string Trigger(TileTrigger trigger) =>
            Text($"trigger.{trigger.ToString().ToLowerInvariant()}.desc", trigger.ToString());

        /// <summary>
        /// 효과 하나의 설명. Strings.csv의 effect.&lt;클래스 이름에서 Effect를 뺀 소문자&gt;.desc ({필드}에 효과 값이 들어감).
        /// 상태를 얻는 효과는 status.&lt;id 소문자&gt;.gain. 표에 없으면 클래스 이름.
        /// </summary>
        public static string Describe(Effect effect)
        {
            if (effect == null) return "";
            if (effect is AddStatusToSelfEffect gain)
                return Text($"status.{gain.statusId.ToLowerInvariant()}.gain", StatusName(gain.statusId), effect);
            var name = effect.GetType().Name.Replace("Effect", "");
            return Text($"effect.{name.ToLowerInvariant()}.desc", name, effect);
        }

        /// <summary>효과들의 설명을 한 줄로.</summary>
        public static string Describe(IEnumerable<Effect> effects) =>
            string.Join(" ", effects.Where(e => e != null).Select(Describe));

        /// <summary>효과가 거는 상태의 용어 설명 ("무통증 : 피해를 받을 때마다 ..."). status.&lt;id 소문자&gt;.desc가 없으면 null.</summary>
        public static string StatusGlossary(Effect effect)
        {
            string id = effect switch
            {
                AddStatusToSelfEffect e => e.statusId,
                AddStatusEffect e => e.statusId,
                _ => null,
            };
            if (id == null) return null;
            var key = $"status.{id.ToLowerInvariant()}.desc";
            return Loc.Has(key) ? $"{StatusName(id)} : {Loc.Get(key)}" : null;
        }

        public static string StatusName(string id) => Loc.Get($"status.{id.ToLowerInvariant()}.name", id);

        static string Text(string key, string fallback, params object[] sources) =>
            Loc.Has(key) ? Loc.Format(key, sources) : fallback;
    }
}
