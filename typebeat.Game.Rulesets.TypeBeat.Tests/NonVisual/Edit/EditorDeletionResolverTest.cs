// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


using NUnit.Framework;
using typebeat.Game.Screens.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Tests.NonVisual.Edit
{
    /// <summary>
    /// One press, one meaning: the precedence a Delete/Cut resolves by, with the case the old
    /// surfaces got wrong pinned first — a caret in an external void beats the line the playhead
    /// left selected, while an explicit selection still beats the caret.
    /// </summary>
    [TestFixture]
    public class EditorDeletionResolverTest
    {
        private static EditorDeletionTarget resolve(
            bool locked = false, int lines = 0, bool lineSelected = false,
            int words = 0, bool inVoid = false, int caretWord = -1)
            => EditorDeletionResolver.Resolve(locked, lines, lineSelected, words, inVoid, caretWord);

        [Test]
        public void ACaretInAVoidBeatsTheLineThePlayheadLeftSelected()
            => Assert.That(resolve(lineSelected: true, inVoid: true).Kind, Is.EqualTo(EditorDeletionKind.Void));

        [Test]
        public void AnExplicitSectionBeatsTheCaret()
            => Assert.That(resolve(lines: 2, inVoid: true).Kind, Is.EqualTo(EditorDeletionKind.Lines));

        [Test]
        public void AWordSelectionBeatsTheCaret()
            => Assert.That(resolve(words: 2, inVoid: true, caretWord: 3).Kind, Is.EqualTo(EditorDeletionKind.Words));

        [Test]
        public void ASelectedLineWithTheCaretInsideAWordDeletesTheLine()
            => Assert.That(resolve(lineSelected: true, caretWord: 1).Kind, Is.EqualTo(EditorDeletionKind.Lines));

        [Test]
        public void ACaretInsideAWordWithNothingSelectedDeletesThatWord()
        {
            var target = resolve(caretWord: 4);
            Assert.That(target.Kind, Is.EqualTo(EditorDeletionKind.Words));
            Assert.That(target.WordIndex, Is.EqualTo(4));
        }

        [Test]
        public void ACaretInAVoidWithNothingSelectedClosesTheVoid()
            => Assert.That(resolve(inVoid: true).Kind, Is.EqualTo(EditorDeletionKind.Void));

        [Test]
        public void NothingSelectedAndTheCaretOnNoObjectDeletesNothing()
            => Assert.That(resolve().Kind, Is.EqualTo(EditorDeletionKind.None));

        [Test]
        public void ALockedMapDeletesNothing()
            => Assert.That(resolve(locked: true, lines: 3, words: 2, inVoid: true).Kind, Is.EqualTo(EditorDeletionKind.None));

        [Test]
        public void AWordSelectionOfOneStillBeatsTheVoid()
            => Assert.That(resolve(words: 1, inVoid: true).Kind, Is.EqualTo(EditorDeletionKind.Words));

        [Test]
        public void ASingleSelectedLineWithTheCaretOnNoObjectDeletesTheLine()
            => Assert.That(resolve(lineSelected: true).Kind, Is.EqualTo(EditorDeletionKind.Lines));

        [TestCase(1500, 0)]
        [TestCase(1000, 0)]  // exactly on the first start: that word is beginning
        [TestCase(2000, 1)]  // exactly on the shared edge: the second word, not the first
        [TestCase(2500, 1)]
        [TestCase(3000, -1)] // exactly on the last end: in no word
        [TestCase(500, -1)]
        public void TheCaretPointsAtTheSpanItIsInside(double time, int expected)
        {
            var spans = new (double Start, double End)[] { (1000, 2000), (2000, 3000) };
            Assert.That(EditorDeletionResolver.SpanIndexAt(spans, time), Is.EqualTo(expected));
        }

        [Test]
        public void AnEmptySheetPointsAtNothing()
            => Assert.That(EditorDeletionResolver.SpanIndexAt(System.Array.Empty<(double, double)>(), 1000), Is.EqualTo(-1));
    }
}
