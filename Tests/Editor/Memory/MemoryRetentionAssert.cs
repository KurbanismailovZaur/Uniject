using System;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Uniject.Tests.Memory
{
    // Mono scans thread stacks conservatively: a reference left in a stack slot by an earlier call keeps
    // its object alive until something overwrites that slot. Before collecting, this helper zeroes the
    // stack below its own small frame, where the test's earlier calls ran. Mono does not zero stackalloc
    // memory, so the buffers are cleared explicitly.
    internal static class MemoryRetentionAssert
    {
        private const int StackClearSize = 64 * 1024;

        // A conservative scan still keeps a payload alive now and then. Such a false retention changes
        // from run to run, while a real leak repeats in every attempt, so retention tests retry.
        public const int Retries = 3;

        // Payloads must be created in a separate NoInlining method which returns only weak references.
        // Do not inspect Target in the test before collecting: Mono may keep that temporary alive.
        public static void Collected(object owner, params WeakReference[] references)
        {
            Span<byte> slots = stackalloc byte[StackClearSize];
            slots.Clear();
            CollectedAfterClearing(owner, references);
        }

        public static void Retained(object owner, params WeakReference[] references)
        {
            try
            {
                Collect();
                for (var i = 0; i < references.Length; i++)
                    Assert.That(references[i].IsAlive, Is.True, $"Reference {i} should still be owned.");
            }
            finally
            {
                GC.KeepAlive(owner);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CollectedAfterClearing(object owner, WeakReference[] references)
        {
            try
            {
                for (var attempt = 0; attempt < 4; attempt++)
                {
                    Collect();
                    if (AllCollected(references))
                        return;
                }

                for (var i = 0; i < references.Length; i++)
                    Assert.That(references[i].IsAlive, Is.False, $"Reference {i} is still retained.");
            }
            finally
            {
                // A passing test must prove the live owner released the payload.
                GC.KeepAlive(owner);
            }
        }

        private static void Collect()
        {
            ClearStack();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        // WeakReference.IsAlive reads Target in Mono, so every check leaves the payload on the stack below.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static byte ClearStack()
        {
            Span<byte> slots = stackalloc byte[StackClearSize];
            slots.Clear();
            return slots[slots.Length - 1];
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool AllCollected(WeakReference[] references)
        {
            foreach (var reference in references)
            {
                if (reference.IsAlive)
                    return false;
            }

            return true;
        }
    }
}
