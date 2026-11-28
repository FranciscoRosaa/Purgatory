using UnityEngine;
using UnityEngine.UI;

/// <summary>A true diamond hit target and a crisp selected border.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class PerkDiamondGraphic : MaskableGraphic, ICanvasRaycastFilter
{
    private bool selected;
    private Color background=new Color(.025f,.05f,.035f,.97f);
    private Color border=new Color(.01f,.02f,.015f,1f),selectedBorder=Color.white;
    private float borderWidth=2f;
    internal void Configure(Color fill,Color normalBorder,Color focusBorder,float width)
    {
        background=fill;border=normalBorder;selectedBorder=focusBorder;borderWidth=Mathf.Max(0f,width);SetVerticesDirty();
    }
    public bool Selected
    {
        get=>selected;
        set{if(selected==value)return;selected=value;SetVerticesDirty();}
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float radius=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.5f;
        AddDiamond(vh,radius,selected?selectedBorder:border);
        AddDiamond(vh,Mathf.Max(0f,radius-borderWidth),background);
    }
    private void AddDiamond(VertexHelper vh,float radius,Color tint)
    {
        int start=vh.currentVertCount;
        Color32 vertexColor=tint*color;
        Vector2 center=rectTransform.rect.center;
        vh.AddVert(center+Vector2.up*radius,vertexColor,Vector2.zero);
        vh.AddVert(center+Vector2.right*radius,vertexColor,Vector2.zero);
        vh.AddVert(center+Vector2.down*radius,vertexColor,Vector2.zero);
        vh.AddVert(center+Vector2.left*radius,vertexColor,Vector2.zero);
        vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start+2,start+3,start);
    }
    public bool IsRaycastLocationValid(Vector2 screenPoint,Camera eventCamera)
    {
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,screenPoint,eventCamera,out var local))return false;
        local-=rectTransform.rect.center;
        float radius=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.5f;
        return Mathf.Abs(local.x)+Mathf.Abs(local.y)<=radius;
    }
}
