using System.IO;
using HnMetal.Core;
using Xunit;

public class PerfilMemoriaTests
{
    [Fact]
    public void Favoritos_e_recentes_guardam_ordem_e_limite()
    {
        string antes = ProfileMemory.Folder;
        ProfileMemory.Folder = Path.Combine(Path.GetTempPath(), "hn_perfis_" + System.Guid.NewGuid().ToString("N"));
        try
        {
            Assert.Empty(ProfileMemory.Favorites());
            Assert.True(ProfileMemory.ToggleFavorite("W 200 x 26,6"));
            Assert.True(ProfileMemory.ToggleFavorite("Ue 150x60x20x2,00"));
            Assert.True(ProfileMemory.IsFavorite("w 200 x 26,6"));
            Assert.False(ProfileMemory.ToggleFavorite("W 200 x 26,6"));          // desmarca
            Assert.Equal(new[] { "Ue 150x60x20x2,00" }, ProfileMemory.Favorites());

            for (int i = 0; i < ProfileMemory.MaxRecent + 5; i++) ProfileMemory.Touch("P" + i);
            ProfileMemory.Touch("P10");                                           // repetido sobe para o topo, sem duplicar
            var r = ProfileMemory.Recents();
            Assert.Equal(ProfileMemory.MaxRecent, r.Count);
            Assert.Equal("P10", r[0]);
            Assert.Single(r.FindAll(x => x == "P10"));
        }
        finally { try { Directory.Delete(ProfileMemory.Folder, true); } catch { } ProfileMemory.Folder = antes; }
    }
}
