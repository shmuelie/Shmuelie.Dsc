namespace Shmuelie.Dsc.ExportMatcher.Matching;

/// <summary>
/// Solves the linear assignment problem to maximize total pair weights.
/// </summary>
internal static class OptimalAssignment
{
    /// <summary>
    /// Finds a maximum-weight assignment of row items to distinct columns, returning <c>-1</c> for unmatched rows.
    /// </summary>
    /// <param name="weights">Matrix of pairwise similarity weights indexed as <c>[row, column]</c>.</param>
    /// <param name="rowCount">Number of rows in <paramref name="weights"/>.</param>
    /// <param name="colCount">Number of columns in <paramref name="weights"/>.</param>
    /// <returns>An array of length <paramref name="rowCount"/> mapping each row index to its assigned column index or <c>-1</c>.</returns>
    internal static int[] Maximize(double[,] weights, int rowCount, int colCount)
    {
        int[] result = new int[rowCount];
        Array.Fill(result, -1);
        if (rowCount == 0 || colCount == 0)
        {
            return result;
        }

        bool transposed = rowCount > colCount;
        int n = transposed ? colCount : rowCount;
        int m = transposed ? rowCount : colCount;

        // Hungarian algorithm on n <= m with 1-based indexing for dummy column 0.
        double[] u = new double[n + 1];
        double[] v = new double[m + 1];
        int[] p = new int[m + 1];
        int[] way = new int[m + 1];
        double[] minv = new double[m + 1];
        bool[] used = new bool[m + 1];

        for (int i = 1; i <= n; i++)
        {
            p[0] = i;
            int j0 = 0;
            Array.Fill(minv, double.PositiveInfinity);
            Array.Clear(used);

            do
            {
                used[j0] = true;
                int i0 = p[j0];
                double delta = double.PositiveInfinity;
                int j1 = 0;

                for (int j = 1; j <= m; j++)
                {
                    if (used[j])
                    {
                        continue;
                    }

                    double w = transposed ? weights[j - 1, i0 - 1] : weights[i0 - 1, j - 1];
                    double cur = -w - u[i0] - v[j];
                    if (cur < minv[j])
                    {
                        minv[j] = cur;
                        way[j] = j0;
                    }

                    if (minv[j] < delta)
                    {
                        delta = minv[j];
                        j1 = j;
                    }
                }

                for (int j = 0; j <= m; j++)
                {
                    if (used[j])
                    {
                        u[p[j]] += delta;
                        v[j] -= delta;
                    }
                    else
                    {
                        minv[j] -= delta;
                    }
                }

                j0 = j1;
            }
            while (p[j0] != 0);

            do
            {
                int j1 = way[j0];
                p[j0] = p[j1];
                j0 = j1;
            }
            while (j0 != 0);
        }

        for (int j = 1; j <= m; j++)
        {
            if (p[j] == 0)
            {
                continue;
            }

            int row = transposed ? j - 1 : p[j] - 1;
            int col = transposed ? p[j] - 1 : j - 1;
            result[row] = col;
        }

        return result;
    }
}