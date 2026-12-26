using System.Linq.Expressions;

static class Workload
{
    public static ValueTask<int> Run()
    {
        int sum = 0;
        for (int i = 0; i < 100; i++)
        {
            var x = Expression.Parameter(typeof(int));
            var body = Expression.Add(x, Expression.Constant(i));
            sum += Expression.Lambda<Func<int, int>>(body, x).Compile()(i);
        }
        return new(sum);
    }
}
