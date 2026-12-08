using System;

namespace ChasseGalerie.ProceduralTerrain
{
    public static class TerrainGeoProjection
    {
        const double SemiMajor = 6378137.0;
        const double Flattening = 1.0 / 298.257222101;
        const double LatitudeOfOrigin = 49.0 * Math.PI / 180.0;
        const double LongitudeOfOrigin = -95.0 * Math.PI / 180.0;
        const double StandardParallel1 = 49.0 * Math.PI / 180.0;
        const double StandardParallel2 = 77.0 * Math.PI / 180.0;

        static readonly double EccentricitySquared = Flattening * (2.0 - Flattening);
        static readonly double Eccentricity = Math.Sqrt(EccentricitySquared);
        static readonly double ConeConstant;
        static readonly double ScaleFactor;
        static readonly double RhoAtOrigin;

        static TerrainGeoProjection()
        {
            var m1 = MeridianScale(StandardParallel1);
            var m2 = MeridianScale(StandardParallel2);
            var t1 = TangentRatio(StandardParallel1);
            var t2 = TangentRatio(StandardParallel2);
            ConeConstant = Math.Log(m1 / m2) / Math.Log(t1 / t2);
            ScaleFactor = m1 / (ConeConstant * Math.Pow(t1, ConeConstant));
            RhoAtOrigin = SemiMajor * ScaleFactor * Math.Pow(TangentRatio(LatitudeOfOrigin), ConeConstant);
        }

        public static void Project(double latitude, double longitude, out double east, out double north)
        {
            var lat = latitude * Math.PI / 180.0;
            var lon = longitude * Math.PI / 180.0;
            var rho = SemiMajor * ScaleFactor * Math.Pow(TangentRatio(lat), ConeConstant);
            var theta = ConeConstant * (lon - LongitudeOfOrigin);
            east = rho * Math.Sin(theta);
            north = RhoAtOrigin - rho * Math.Cos(theta);
        }

        public static void Unproject(double east, double north, out double latitude, out double longitude)
        {
            var dy = RhoAtOrigin - north;
            var rho = Math.Sqrt(east * east + dy * dy);
            if (ConeConstant < 0.0) rho = -rho;

            var theta = Math.Atan2(east, dy);
            var t = Math.Pow(rho / (SemiMajor * ScaleFactor), 1.0 / ConeConstant);
            var phi = Math.PI / 2.0 - 2.0 * Math.Atan(t);

            for (var i = 0; i < 12; i++)
            {
                var sin = Math.Sin(phi);
                var next = Math.PI / 2.0 - 2.0 * Math.Atan(
                    t * Math.Pow((1.0 - Eccentricity * sin) / (1.0 + Eccentricity * sin), Eccentricity / 2.0));

                var delta = Math.Abs(next - phi);
                phi = next;
                if (delta < 1e-12) break;
            }

            latitude = phi * 180.0 / Math.PI;
            longitude = theta / ConeConstant + LongitudeOfOrigin;
            longitude *= 180.0 / Math.PI;
        }

        static double MeridianScale(double latitude)
        {
            var sin = Math.Sin(latitude);
            return Math.Cos(latitude) / Math.Sqrt(1.0 - EccentricitySquared * sin * sin);
        }

        static double TangentRatio(double latitude)
        {
            var sin = Math.Sin(latitude);
            return Math.Tan(Math.PI / 4.0 - latitude / 2.0) /
                   Math.Pow((1.0 - Eccentricity * sin) / (1.0 + Eccentricity * sin), Eccentricity / 2.0);
        }
    }
}
