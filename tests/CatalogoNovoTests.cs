using System;
using System.Linq;
using HnMetal.Core;
using HnMetal.Tests;
using Xunit;

public class CatalogoNovoTests
{
    [Theory]
    [InlineData("CS 250x52", 250, 250, 8.0, 9.5)]
    [InlineData("VS 400x32", 400, 140, 4.75, 8.0)]
    [InlineData("HE 200 A", 190, 200, 6.5, 10.0)]
    [InlineData("IPE 300", 300, 150, 7.1, 10.7)]
    [InlineData("W610x82,0", 599, 178, 10.0, 12.8)]
    public void Familias_novas_carregam(string nome, double d, double bf, double tw, double tf)
    {
        Apoio.Catalogo();
        var p = Catalog.Find(nome);
        Assert.NotNull(p);
        Assert.Equal(new[] { d, bf, tw, tf }, new[] { p.D, p.Bf, p.Tw, p.Tf });
    }

    [Fact]
    public void Soldados_tem_peso_coerente_com_a_geometria()
    {
        Apoio.Catalogo();
        Assert.DoesNotContain(Catalog.LoadWarnings, w => w.Contains("soldado") || w.Contains("IPE") || w.Contains("HE.csv") || w.Contains("IPN"));
        var sold = Catalog.AllProfiles.Where(p => p.Name.StartsWith("CS ") || p.Name.StartsWith("CVS ") || p.Name.StartsWith("VS ")).ToList();
        Assert.Equal(38 + 43 + 82, sold.Count);
        foreach (var p in sold)
        {
            double kg = (2 * p.Bf * p.Tf + (p.D - 2 * p.Tf) * p.Tw) * 7.85e-3;   // três chapas, sem raio
            Assert.True(Math.Abs(kg - p.KgM) / p.KgM < 0.012, p.Name);
        }
    }
}
