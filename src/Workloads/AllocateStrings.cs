static class Workload
{
    public static ValueTask<int> Run()
    {
        var strings = new string[1024];
        int chars = 0;
        for (int i = 0; i < strings.Length; i++)
        {
            strings[i] = new string('a', 1000 + i);
            chars += strings[i].Length;
        }
        GC.KeepAlive(strings);
        return new(chars);
    }
}
