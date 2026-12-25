using UnityEngine;
using static Ingredient;

public class DrinkVisuals : MonoBehaviour
{
    Cup cup;
    Layer liquid, cap;
    readonly Transform[] ice = new Transform[3];
    MaterialPropertyBlock colors;

    // Each layer owns one small mesh. Reuse its vertex array as the fill changes.
    class Layer
    {
        public MeshRenderer renderer;
        public Mesh mesh;
        public Vector3[] points;
    }

    public static MeshRenderer Part(Transform parent, string label, Material material, Mesh shape)
    {
        var go = new GameObject(label);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = shape;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.enabled = false;
        return renderer;
    }

    public static void Tint(MeshRenderer renderer, Color tint, MaterialPropertyBlock block)
    {
        block.SetColor("_BaseColor", tint);
        renderer.SetPropertyBlock(block);
    }

    Vector3[] cylinder;

    Layer MakeLayer(string label, Material material, Mesh shape)
    {
        var mesh = Instantiate(shape);
        mesh.MarkDynamic();
        return new Layer { mesh = mesh, points = mesh.vertices, renderer = Part(transform,label,material,mesh) };
    }

    public void Initialize(Cup owner, Material material, Mesh cube, Mesh shape)
    {
        cup = owner;
        colors = new MaterialPropertyBlock();
        cylinder = shape.vertices;
        liquid = MakeLayer("Drink",material,shape);
        cap = MakeLayer("Surface",material,shape);
        Vector3[] offsets = { new(-.018f,0,-.013f), new(.019f,0,-.017f), new(.005f,0,.021f) };
        for (int i=0; i<3; i++)
        {
            var item = Part(transform,"Ice",material,cube);
            Tint(item,i==1 ? new Color32(230,249,252,255) : RecipeBook.Doses[Ice].Color,colors);
            ice[i] = item.transform;
            ice[i].localScale = new Vector3(.019f,.018f,.019f);
            ice[i].localPosition = offsets[i];
            ice[i].localRotation = Quaternion.Euler(0,-i*.7f*Mathf.Rad2Deg,0);
            item.enabled = true;
            item.gameObject.SetActive(false);
        }
    }

    void Shape(Layer layer, float bottom, float top, Color color)
    {
        layer.renderer.enabled = top - bottom > .0001f;
        if (!layer.renderer.enabled) return;
        for (int i=0; i<cylinder.Length; i++)
        {
            Vector3 v = cylinder[i];
            float y = Mathf.Lerp(bottom,top,v.y+.5f);
            float radius = Mathf.Lerp(cup.Small ? .04f : .049f,cup.Radius,y/cup.Height)-.005f;
            layer.points[i] = new Vector3(v.x*radius,y,v.z*radius);
        }
        layer.mesh.vertices = layer.points;
        layer.mesh.RecalculateBounds();
        Tint(layer.renderer,color,colors);
    }

    public void Refresh()
    {
        var baseId = cup.Has(Chocolate) ? Chocolate : cup.Has(Milk) ? Milk : cup.Has(Water) ? Water : Espresso;
        var color = RecipeBook.Doses[baseId].Color;
        if (cup.Pending is Ingredient id && id != Foam && id != Ice)
            color = Color.Lerp(color.linear,RecipeBook.Doses[id].Color.linear,cup.Progress).gamma;
        bool foamy = cup.Has(Foam) || cup.Pending == Foam;
        float thickness = foamy ? .015f*(cup.Has(Foam) ? 1 : cup.Progress) : .0025f*cup.Fill;
        var cream = RecipeBook.Doses[Foam].Color;
        Shape(liquid,cup.Inside,cup.Top-thickness,color);
        Shape(cap,cup.Top-thickness,cup.Top,foamy ? cream : Color.Lerp(color.linear,cream.linear,.24f).gamma);
        int count = cup.Has(Ice) ? 3 : cup.Pending == Ice ? (int)(cup.Progress*4) : 0;
        for (int i=0;i<3;i++)
        {
            var p = ice[i].localPosition;
            p.y = Mathf.Min(cup.Top-.007f,cup.Height-.011f);
            ice[i].localPosition = p;
            ice[i].gameObject.SetActive(i<count);
        }
    }

    void OnDestroy()
    {
        if (liquid != null) Destroy(liquid.mesh);
        if (cap != null) Destroy(cap.mesh);
    }
}
