namespace GCode.RetractionAnalyzer.Core.Geometry;

public static class DistanceCalculator
{
    public static double XY(Point3D start, Point3D end)
    {
        double deltaX = end.X - start.X;
        double deltaY = end.Y - start.Y;

        return Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));
    }

    public static double XYZ(Point3D start, Point3D end)
    {
        double deltaX = end.X - start.X;
        double deltaY = end.Y - start.Y;
        double deltaZ = end.Z - start.Z;

        return Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY) + (deltaZ * deltaZ));
    }
}
