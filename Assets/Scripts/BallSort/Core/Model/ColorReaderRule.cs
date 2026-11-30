using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Adds the Color Reader restrictions to another rule:
    ///   - Input only: a Color Reader can never be selected or used as a source, whatever its contents.
    ///   - A move into a Color Reader is allowed only if the inner rule allows it AND the incoming group's color is the
    ///     reader's required color, so capacity, color stacking and completion locks still apply.
    /// Every other move is decided by the inner rule alone. Undo is not a move: it restores a snapshot
    /// (<see cref="GameSession.TryUndo"/>) and never asks this rule, so it can take balls back out of a reader.
    /// </summary>
    public sealed class ColorReaderRule : ITransferRule
    {
        private readonly ITransferRule inner;
        private readonly Dictionary<string, ColorReader> readersByBottle;

        public IReadOnlyCollection<ColorReader> Readers => readersByBottle.Values;

        public ColorReaderRule(ITransferRule inner, IEnumerable<ColorReader> readers)
        {
            this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
            if (readers == null) throw new ArgumentNullException(nameof(readers));

            readersByBottle = new Dictionary<string, ColorReader>(StringComparer.Ordinal);
            foreach (ColorReader reader in readers)
            {
                if (reader == null) throw new ArgumentException("Readers can't contain null.", nameof(readers));
                if (!readersByBottle.TryAdd(reader.BottleId, reader))
                    throw new ArgumentException($"Bottle '{reader.BottleId}' has more than one Color Reader.", nameof(readers));
            }
        }

        public bool TryGetReader(Bottle bottle, out ColorReader reader)
        {
            if (bottle != null) return readersByBottle.TryGetValue(bottle.Id, out reader);
            reader = null;
            return false;
        }

        private bool IsReader(Bottle bottle) => bottle != null && readersByBottle.ContainsKey(bottle.Id);

        public bool CanSelect(Bottle source) => !IsReader(source) && inner.CanSelect(source);

        public TransferResult Evaluate(Bottle source, Bottle destination)
        {
            if (source != destination && IsReader(source)) return TransferResult.SourceIsColorReader;

            TransferResult result = inner.Evaluate(source, destination);
            if (result != TransferResult.Allowed) return result;
            if (TryGetReader(destination, out ColorReader reader) && !reader.Accepts(source.Top))
                return TransferResult.ColorReaderMismatch;
            return result;
        }
    }
}
