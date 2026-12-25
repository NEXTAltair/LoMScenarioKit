// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
#if NETFRAMEWORK
namespace System
{
    // NVorbis (src/ThirdParty/NVorbis) は Span と Memory を使うが、ゲームの Mono にも .NET Framework 4.7.2 にも無い。
    // System.Memory.dll 一式を配ると他の MOD の同名 DLL と版が食い違うことがあるので、NVorbis が使う範囲だけをここに置く。
    // 公開の型なのは、NVorbis の公開メソッドの引数になっているため。

    /// <summary>配列の一部分。本物と違い、配列だけを指せる。</summary>
    public readonly struct Span<T>
    {
        private readonly T[] _array;
        private readonly int _start;

        public Span(T[] array)
        {
            _array = array;
            _start = 0;
            Length = array == null ? 0 : array.Length;
        }

        public Span(T[] array, int start, int length)
        {
            if (array == null ? start != 0 || length != 0 : (uint)start > (uint)array.Length || (uint)length > (uint)(array.Length - start))
                throw new ArgumentOutOfRangeException();
            _array = array;
            _start = start;
            Length = length;
        }

        public int Length { get; }

        public bool IsEmpty => Length == 0;

        public T this[int index]
        {
            get => _array[Checked(index)];
            set => _array[Checked(index)] = value;
        }

        private int Checked(int index)
        {
            if ((uint)index >= (uint)Length)
                throw new IndexOutOfRangeException();
            return _start + index;
        }

        public static implicit operator Span<T>(T[] array) => new Span<T>(array);

        public static bool operator ==(Span<T> left, Span<T> right) =>
            left._array == right._array && left._start == right._start && left.Length == right.Length;

        public static bool operator !=(Span<T> left, Span<T> right) => !(left == right);

        public override bool Equals(object obj) => obj is Span<T> other && this == other;

        public override int GetHashCode() => Length;
    }

    /// <summary>配列の一部分 (フィールドに持てる形)。</summary>
    public readonly struct Memory<T>
    {
        private readonly T[] _array;
        private readonly int _start;

        public Memory(T[] array) : this(array, 0, array.Length)
        {
        }

        public Memory(T[] array, int start, int length)
        {
            if ((uint)start > (uint)array.Length || (uint)length > (uint)(array.Length - start))
                throw new ArgumentOutOfRangeException();
            _array = array;
            _start = start;
            Length = length;
        }

        public static Memory<T> Empty => default;

        public int Length { get; }

        public Span<T> Span => new Span<T>(_array, _start, Length);

        public Memory<T> Slice(int start) => Slice(start, Length - start);

        public Memory<T> Slice(int start, int length)
        {
            if ((uint)start > (uint)Length || (uint)length > (uint)(Length - start))
                throw new ArgumentOutOfRangeException();
            return length == 0 ? default : new Memory<T>(_array, _start + start, length);
        }

        public void CopyTo(Memory<T> destination)
        {
            if (Length > destination.Length)
                throw new ArgumentException();
            if (Length > 0)
                Array.Copy(_array, _start, destination._array, destination._start, Length);
        }
    }
}
#endif
