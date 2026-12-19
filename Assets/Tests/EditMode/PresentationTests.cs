using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class PresentationTests
{
    [TestCase("NaplesDusk", 0)]
    [TestCase("NaplesNight", 1)]
    public void CinematicSkyHasTheExpectedLighting(string name, int night)
    {
        var sky = Resources.Load<Material>(name);
        Assert.That(sky.shader.name, Is.EqualTo("Let Him Cook/Spaccanapoli"));
        Assert.That(ShaderUtil.ShaderHasError(sky.shader), Is.False);
        Assert.That(sky.GetFloat("_Night"), Is.EqualTo(night));
    }

    [TestCase(0)]
    [TestCase(1)]
    public void EachQualityLevelGradesTheWorldBeforeTransparentType(int quality)
    {
        var pipeline = new SerializedObject(QualitySettings.GetRenderPipelineAssetAt(quality));
        var renderer = pipeline.FindProperty("m_RendererDataList").GetArrayElementAtIndex(
            pipeline.FindProperty("m_DefaultRendererIndex").intValue).objectReferenceValue;
        var features = new SerializedObject(renderer).FindProperty("m_RendererFeatures");
        var pass = Enumerable.Range(0, features.arraySize)
            .Select(i => features.GetArrayElementAtIndex(i).objectReferenceValue)
            .Single(o => o != null && o.name == "Trattoria print");
        var data = new SerializedObject(pass);
        Assert.That(data.FindProperty("m_Active").boolValue, Is.True);
        Assert.That(data.FindProperty("injectionPoint").intValue, Is.EqualTo(450), "Before transparents");
        Assert.That(data.FindProperty("fetchColorBuffer").boolValue, Is.True);
        var material = (Material)data.FindProperty("passMaterial").objectReferenceValue;
        Assert.That(material.shader.name, Is.EqualTo("Let Him Cook/Trattoria Print"));
        Assert.That(ShaderUtil.ShaderHasError(material.shader), Is.False);
        Assert.That(material.GetFloat("_Lines"), Is.InRange(270f, 480f));
    }
}
