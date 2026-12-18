using HnMetal.Core;

namespace HnMetal
{
    /// <summary>Mudanças pedidas na janela de propriedades (null = manter o que cada peça tem).</summary>
    public class MemberEdit
    {
        public string Profile, Material, Note, Role, Group;
        public double? Rotation;
        public Justify? Justify;
        public MemberKind? Kind;
        /// <summary>Níveis do pilar (2.16): nome do nível e deslocamento; null = não muda.</summary>
        public string LevelBase, LevelTop;
        public double? BaseOff, TopOff;
        public bool HasLevels => LevelBase != null || LevelTop != null || BaseOff.HasValue || TopOff.HasValue;
    }
}
