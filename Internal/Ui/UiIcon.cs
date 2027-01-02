using System;
using Cairo;
using Vintagestory.API.Client;

namespace TrksCore.Internal.Ui;

/// <summary>Small pictures for orders and buttons. They are drawn and not loaded, so they are sharp at every size and take any colour.</summary>
public enum UiIconKind
{
    Paws,
    Come,
    Flag,
    Shield,
    Pick,
    Page,
    House,
    Stop,
    Heart,
    Search,
    Basket,
    Shovel,
    Back,
    Target,
    Bag,
    Ball,
    Wander
}

public static class UiIcon
{
    /// <summary>Paints the picture around its middle.</summary>
    /// <param name="size">From the middle to the edge, in real pixels.</param>
    public static void Draw(Context context, UiIconKind icon, double x, double y, double size, double[] color, double alpha = 1)
    {
        context.Save();
        context.Translate(x, y);
        context.Scale(size, size); // So the shapes below reach from -1 to 1.
        context.LineCap = LineCap.Round;
        context.LineJoin = LineJoin.Round;
        context.LineWidth = 0.18;
        context.SetSourceRGBA(color[0], color[1], color[2], alpha);
        context.NewPath();
        Draw(context, icon);
        context.Restore();
        context.NewPath();
    }

    private static void Draw(Context context, UiIconKind icon)
    {
        switch (icon)
        {
            case UiIconKind.Paws:
                Paw(context, -0.38, 0.42);
                Paw(context, 0.4, -0.4);
                break;
            case UiIconKind.Come:
                Line(context, 0, -1, 0, 0.35);
                Line(context, -0.45, -0.08, 0, 0.38, 0.45, -0.08);
                Line(context, -0.75, 0.9, 0.75, 0.9);
                break;
            case UiIconKind.Flag:
                Line(context, -0.55, 1, -0.55, -0.95);
                Shape(context, -0.5, -0.9, 0.8, -0.5, -0.5, -0.05);
                break;
            case UiIconKind.Shield:
                context.MoveTo(0, -1);
                context.CurveTo(0.3, -0.75, 0.6, -0.7, 0.85, -0.7);
                context.CurveTo(0.9, 0.2, 0.5, 0.75, 0, 1);
                context.CurveTo(-0.5, 0.75, -0.9, 0.2, -0.85, -0.7);
                context.CurveTo(-0.6, -0.7, -0.3, -0.75, 0, -1);
                context.Fill();
                break;
            case UiIconKind.Pick:
                Line(context, -0.75, 0.9, 0.35, -0.35);
                context.MoveTo(-0.35, -0.9);
                context.CurveTo(0.25, -0.95, 0.95, -0.3, 0.9, 0.35);
                context.CurveTo(0.65, -0.1, 0.15, -0.6, -0.35, -0.9);
                context.ClosePath();
                context.LineWidth = 0.1;
                context.FillPreserve();
                context.Stroke();
                break;
            case UiIconKind.Page:
                context.LineWidth = 0.16;
                GuiElement.RoundRectangle(context, -0.7, -0.9, 1.4, 1.8, 0.18);
                context.Stroke();
                Line(context, -0.35, -0.4, 0.35, -0.4);
                Line(context, -0.35, 0, 0.35, 0);
                Line(context, -0.35, 0.4, 0.1, 0.4);
                break;
            case UiIconKind.House:
                Line(context, -0.95, 0, 0, -0.9, 0.95, 0);
                Shape(context, -0.58, 0.12, 0, -0.45, 0.58, 0.12, 0.58, 0.85, 0.2, 0.85, 0.2, 0.3, -0.2, 0.3, -0.2, 0.85, -0.58, 0.85);
                break;
            case UiIconKind.Stop:
                for (int i = 0; i < 8; i++) context.LineTo(Math.Cos(Math.PI / 8 + i * Math.PI / 4) * 0.95, Math.Sin(Math.PI / 8 + i * Math.PI / 4) * 0.95);
                context.ClosePath();
                context.Stroke();
                Line(context, -0.25, -0.35, -0.25, 0.35);
                Line(context, 0.25, -0.35, 0.25, 0.35);
                break;
            case UiIconKind.Heart:
                context.MoveTo(0, 0.9);
                context.CurveTo(-1.5, -0.1, -0.75, -1.25, 0, -0.45);
                context.CurveTo(0.75, -1.25, 1.5, -0.1, 0, 0.9);
                context.Fill();
                break;
            case UiIconKind.Search:
                Circle(context, -0.2, -0.2, 0.62);
                context.LineWidth = 0.26;
                Line(context, 0.32, 0.32, 0.85, 0.85);
                break;
            case UiIconKind.Basket:
                context.Arc(0, -0.05, 0.7, Math.PI, 2 * Math.PI);
                context.Stroke();
                Shape(context, -0.9, 0.02, 0.9, 0.02, 0.62, 0.85, -0.62, 0.85);
                break;
            case UiIconKind.Shovel:
                Line(context, 0.75, -0.75, -0.15, 0.15);
                Line(context, 0.5, -0.95, 0.95, -0.5);
                context.MoveTo(-0.45, -0.1);
                context.LineTo(0.1, 0.45);
                context.CurveTo(0, 0.85, -0.5, 0.95, -0.95, 0.95);
                context.CurveTo(-0.95, 0.5, -0.85, 0, -0.45, -0.1);
                context.Fill();
                break;
            case UiIconKind.Back:
                Line(context, -0.35, -0.95, -0.9, -0.4, -0.35, 0.15);
                context.MoveTo(-0.85, -0.4);
                context.LineTo(0.25, -0.4);
                context.Arc(0.25, 0.2, 0.6, -Math.PI / 2, Math.PI / 2);
                context.LineTo(-0.3, 0.8);
                context.Stroke();
                break;
            case UiIconKind.Target:
                Circle(context, 0, 0, 0.62);
                Line(context, 0, -1, 0, -0.35);
                Line(context, 0, 1, 0, 0.35);
                Line(context, -1, 0, -0.35, 0);
                Line(context, 1, 0, 0.35, 0);
                break;
            case UiIconKind.Bag:
                context.Arc(0, -0.5, 0.35, Math.PI, 2 * Math.PI);
                context.Stroke();
                GuiElement.RoundRectangle(context, -0.75, -0.5, 1.5, 1.4, 0.3);
                context.Stroke();
                Line(context, -0.7, 0.1, 0.7, 0.1);
                Line(context, 0, 0.1, 0, 0.35);
                break;
            case UiIconKind.Ball:
                Circle(context, 0, 0, 0.85);
                context.Arc(-1, 0, 0.75, -0.95, 0.95);
                context.Stroke();
                context.Arc(1, 0, 0.75, Math.PI - 0.95, Math.PI + 0.95);
                context.Stroke();
                break;
            case UiIconKind.Wander:
                // A winding way with a start and an arrow at its end.
                context.Arc(-0.75, 0.75, 0.2, 0, 2 * Math.PI);
                context.Fill();
                context.MoveTo(-0.4, 0.75);
                context.CurveTo(1.5, 0.75, 0.75, -0.05, 0, 0);
                context.CurveTo(-1.1, 0.05, -0.9, -0.65, 0.8, -0.65);
                context.Stroke();
                Line(context, 0.45, -1, 0.85, -0.65, 0.45, -0.3);
                break;
        }
    }

    private static void Path(Context context, double[] points)
    {
        context.NewPath();
        for (int i = 0; i < points.Length; i += 2) context.LineTo(points[i], points[i + 1]);
    }

    private static void Line(Context context, params double[] points)
    {
        Path(context, points);
        context.Stroke();
    }

    private static void Shape(Context context, params double[] points)
    {
        Path(context, points);
        context.ClosePath();
        context.FillPreserve();
        context.LineWidth = 0.14; // Rounds the corners.
        context.Stroke();
        context.LineWidth = 0.18;
    }

    private static void Circle(Context context, double x, double y, double radius)
    {
        context.NewPath();
        context.Arc(x, y, radius, 0, 2 * Math.PI);
        context.Stroke();
    }

    private static void Paw(Context context, double x, double y)
    {
        context.Save();
        context.Translate(x, y);
        context.Rotate(0.25);
        context.Scale(0.52, 0.52);
        context.NewPath();
        UiLook.Oval(context, 0, 0.3, 0.5, 0.4, 0);
        UiLook.Oval(context, -0.66, -0.08, 0.19, 0.28, -0.4);
        UiLook.Oval(context, -0.25, -0.5, 0.2, 0.3, -0.12);
        UiLook.Oval(context, 0.25, -0.5, 0.2, 0.3, 0.12);
        UiLook.Oval(context, 0.66, -0.08, 0.19, 0.28, 0.4);
        context.Fill();
        context.Restore();
    }
}
