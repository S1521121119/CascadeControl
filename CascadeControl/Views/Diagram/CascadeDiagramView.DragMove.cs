using CascadeControl.State;
using CascadeControl.Trees;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace CascadeControl.Views.Diagram
{
    public partial class CascadeDiagramView
    {
        private const float SIBLING_ZONE_HEIGHT_RATIO = 0.75f;
        private const float DROP_ZONE_CORNER_RADIUS = 5f;
        private const float DROP_ZONE_GAP_RATIO = 0.1f;
        private const float DROP_ZONE_MAX_BASE_GAP = 2f;
        private static readonly float[] DROP_ZONE_DASH_PATTERN = { 3.5f, 2.5f };
        private static readonly IReadOnlyList<DropZone> NoDropZones = new DropZone[0];

        private MovePress _move;

        private bool IsMoveDragging => _move != null && _move.Dragged;

        internal virtual bool IsControlKeyDown => (ModifierKeys & Keys.Control) != 0;

        internal MenuNode DragFocusNode => IsMoveDragging ? _move.FocusNode : null;

        internal IReadOnlyList<DropZone> DragDropZones => IsMoveDragging ? _move.DropZones : NoDropZones;

        internal TreeImage DragPreview => IsMoveDragging ? _move.Preview : null;

        internal PointF DragPreviewOffset => IsMoveDragging ? _move.Offset : PointF.Empty;

        internal RectangleF ToClientRectangleF(RectangleF imageBounds)
        {
            GetTransform(out var scale, out var offset);
            return new RectangleF(
                (imageBounds.X * scale) + offset.X,
                (imageBounds.Y * scale) + offset.Y,
                imageBounds.Width * scale,
                imageBounds.Height * scale);
        }

        private bool TryBeginMovePress(MenuNode node, Point location, bool startedWithControl)
        {
            if (!CanEdit) return false;

            _move = new MovePress(location, node, _marks.Contains(node) ? TopMostMarks() : new[] { node }, startedWithControl);
            Capture = true;
            return true;
        }

        private void DragMovePress(Point location)
        {
            var move = _move;
            if (!move.Dragged)
            {
                var drag = SystemInformation.DragSize;
                if (Math.Abs(location.X - move.StartClient.X) <= drag.Width / 2 && Math.Abs(location.Y - move.StartClient.Y) <= drag.Height / 2) return;

                move.Dragged = true;
                if (!_marks.Contains(move.PressedNode)) ClearMultiSelection();
                if (_drawScope == CascadeDiagramDrawScope.WholeTree) _state.TrySelectNode(move.PressedNode);
            }

            move.LastClient = location;
            ScrollTowards(location);
            UpdateMoveDropTarget(location);
        }

        private void UpdateMoveDropTarget(Point location)
        {
            var move = _move;
            if (move == null || !move.Dragged || _image == null) return;

            var isCopy = IsControlKeyDown;
            var point = ToImagePoint(location);

            MenuNode focusNode = null;
            RectangleF focusBounds = RectangleF.Empty;
            IReadOnlyList<DropZone> focusZones = NoDropZones;
            DropZone activeZone = null;

            // 先檢查目前顯示中的錨點區塊：滑鼠一旦移進已畫出的虛線區塊內，即使區塊覆蓋到相鄰節點也維持這個目標。
            if (move.FocusNode != null)
            {
                var currentImageNode = FindStationaryNode(_image, move.FocusNode);
                if (currentImageNode != null && IsCandidateTarget(move, currentImageNode, isCopy))
                {
                    var zones = BuildDropZones(move, currentImageNode.Node, currentImageNode.Bounds, isCopy);
                    var hitZone = FindZoneAt(zones, point);
                    if (hitZone != null)
                    {
                        focusNode = currentImageNode.Node;
                        focusBounds = currentImageNode.Bounds;
                        focusZones = zones;
                        activeZone = hitZone;
                    }
                }
            }

            // 否則依滑鼠位置找出最近的可插入目標節點，標出其外圍可插入區塊並判斷是否落入其中。
            if (focusNode == null && TryFindNearestTarget(move, point, isCopy, out var nearestNode, out var nearestBounds, out var nearestZones))
            {
                focusNode = nearestNode;
                focusBounds = nearestBounds;
                focusZones = nearestZones;
                activeZone = FindZoneAt(nearestZones, point);
            }

            ApplyDropState(focusNode, focusBounds, focusZones, activeZone);
            Cursor = move.Destination != null ? Cursors.Hand : Cursors.No;
        }

        private bool IsCandidateTarget(MovePress move, TreeImageNode imageNode, bool isCopy) =>
            imageNode != null
            && !imageNode.IsGhost
            && !imageNode.IsLeaving
            && !ReferenceEquals(imageNode.Node, _edit?.Placeholder?.Node)
            && (isCopy || !move.IsMoved(imageNode.Node));

        private bool TryFindNearestTarget(
            MovePress move,
            PointF point,
            bool isCopy,
            out MenuNode nearestNode,
            out RectangleF nearestBounds,
            out IReadOnlyList<DropZone> nearestZones)
        {
            nearestNode = null;
            nearestBounds = RectangleF.Empty;
            nearestZones = NoDropZones;

            var bestDistSq = float.MaxValue;
            foreach (var imageNode in _image.Nodes)
            {
                if (!IsCandidateTarget(move, imageNode, isCopy)) continue;

                var distSq = DistanceSquaredToRect(point, imageNode.Bounds);
                if (distSq >= bestDistSq) continue;

                var zones = BuildDropZones(move, imageNode.Node, imageNode.Bounds, isCopy);
                if (zones.Count == 0) continue;

                bestDistSq = distSq;
                nearestNode = imageNode.Node;
                nearestBounds = imageNode.Bounds;
                nearestZones = zones;
            }

            return nearestNode != null;
        }

        private IReadOnlyList<DropZone> BuildDropZones(MovePress move, MenuNode node, RectangleF bounds, bool isCopy)
        {
            var zones = new List<DropZone>(3);
            var h = bounds.Height;
            var siblingHeight = h * SIBLING_ZONE_HEIGHT_RATIO;
            var gap = DropZoneGap(h);

            if (CanInsertSibling(_image, node))
            {
                var before = ValidateDestination(move, new DropDestination(DropKind.InsertSibling, node.Parent, node.SiblingNumber - 1, node, isCopy));
                if (before != null)
                {
                    var topRect = new RectangleF(bounds.Left, bounds.Top - gap - siblingHeight, bounds.Width, siblingHeight);
                    zones.Add(new DropZone(DropZoneSlot.SiblingBefore, topRect, before));
                }

                var after = ValidateDestination(move, new DropDestination(DropKind.InsertSibling, node.Parent, node.SiblingNumber, node, isCopy));
                if (after != null)
                {
                    var bottomRect = new RectangleF(bounds.Left, bounds.Bottom + gap, bounds.Width, siblingHeight);
                    zones.Add(new DropZone(DropZoneSlot.SiblingAfter, bottomRect, after));
                }
            }

            var asChild = ValidateDestination(move, new DropDestination(DropKind.AsChild, node, node.Children.Count, node, isCopy));
            if (asChild != null)
            {
                var rightRect = new RectangleF(bounds.Right + gap, bounds.Top, h, h);
                zones.Add(new DropZone(DropZoneSlot.AsChild, rightRect, asChild));
            }

            return zones;
        }

        private float DropZoneGap(float nodeHeight) =>
            Math.Max(1f, Math.Min(nodeHeight * DROP_ZONE_GAP_RATIO, DROP_ZONE_MAX_BASE_GAP * _zoomFactor));

        private static DropZone FindZoneAt(IReadOnlyList<DropZone> zones, PointF point)
        {
            for (var i = 0; i < zones.Count; i++)
            {
                if (zones[i].Bounds.Contains(point)) return zones[i];
            }

            return null;
        }

        private static float DistanceSquaredToRect(PointF point, RectangleF rect)
        {
            var dx = point.X < rect.Left ? rect.Left - point.X : (point.X > rect.Right ? point.X - rect.Right : 0f);
            var dy = point.Y < rect.Top ? rect.Top - point.Y : (point.Y > rect.Bottom ? point.Y - rect.Bottom : 0f);
            return (dx * dx) + (dy * dy);
        }

        private bool CanInsertSibling(TreeImage shown, MenuNode node) =>
            node != null
            && node.Parent != null
            && !(_drawScope == CascadeDiagramDrawScope.SelectedSubtree
                 && shown.Nodes.Count > 0
                 && ReferenceEquals(node, shown.Nodes[0].Node));

        private static DropDestination ValidateDestination(MovePress move, DropDestination candidate)
        {
            if (candidate == null || candidate.Parent == null) return null;
            if (move.IsMoved(candidate.Parent)) return null;
            if (candidate.Kind == DropKind.AsChild && move.IsMoved(candidate.Anchor)) return null;
            if (!candidate.IsCopy && CascadeState.IsNoOpMove(move.Nodes, candidate.Parent, candidate.Position)) return null;

            return candidate;
        }

        private static TreeImageNode FindStationaryNode(TreeImage image, MenuNode node) =>
            image == null || node == null
                ? null
                : image.Nodes.FirstOrDefault(imageNode => !imageNode.IsGhost && ReferenceEquals(imageNode.Node, node));

        private void ApplyDropState(MenuNode focusNode, RectangleF focusBounds, IReadOnlyList<DropZone> focusZones, DropZone activeZone)
        {
            var move = _move;
            var destination = activeZone?.Destination;
            var focusChanged = !ReferenceEquals(move.FocusNode, focusNode)
                || move.FocusBounds != focusBounds
                || !ZonesEqual(move.DropZones, focusZones);

            move.FocusNode = focusNode;
            move.FocusBounds = focusBounds;
            move.DropZones = focusZones;

            var destinationChanged = SetDropDestination(destination, destination != null ? focusBounds : RectangleF.Empty);
            if (!destinationChanged && focusChanged) Invalidate();
        }

        private static bool ZonesEqual(IReadOnlyList<DropZone> left, IReadOnlyList<DropZone> right)
        {
            if (left.Count != right.Count) return false;
            for (var i = 0; i < left.Count; i++)
            {
                if (left[i].Slot != right[i].Slot || left[i].Bounds != right[i].Bounds || !Equals(left[i].Destination, right[i].Destination))
                    return false;
            }

            return true;
        }

        private void PaintDropZones(Graphics graphics)
        {
            var move = _move;
            if (move == null || !move.Dragged || move.FocusNode == null || move.DropZones.Count == 0) return;

            var accent = SystemColors.Highlight;
            var focusRect = ToClientRectangleF(move.FocusBounds);
            var previousSmoothing = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                using (var focusPen = new Pen(Color.FromArgb(move.Destination != null ? 210 : 140, accent), move.Destination != null ? 2f : 1.5f))
                {
                    var outline = RectangleF.Inflate(focusRect, 1.5f, 1.5f);
                    graphics.DrawRectangle(focusPen, outline.X, outline.Y, outline.Width, outline.Height);
                }

                var iconBaseDiameter = focusRect.Height * 0.55f;
                foreach (var zone in move.DropZones)
                {
                    var rect = ToClientRectangleF(zone.Bounds);
                    if (rect.Width < 2f || rect.Height < 2f) continue;

                    var isActive = move.Destination != null && zone.Destination.Equals(move.Destination);
                    DrawDropZone(graphics, rect, accent, iconBaseDiameter, isActive);
                }
            }
            finally
            {
                graphics.SmoothingMode = previousSmoothing;
            }
        }

        private static void DrawDropZone(Graphics graphics, RectangleF rect, Color accent, float iconBaseDiameter, bool isActive)
        {
            var radius = Math.Min(DROP_ZONE_CORNER_RADIUS, Math.Min(rect.Width, rect.Height) * 0.35f);
            var fillColor = isActive ? Color.FromArgb(225, 214, 234, 255) : Color.FromArgb(195, 245, 249, 255);
            var borderColor = isActive ? accent : Color.FromArgb(190, accent);
            var borderWidth = isActive ? 2f : 1.5f;

            using (var path = CreateDropZonePath(rect, radius))
            using (var fill = new SolidBrush(fillColor))
            using (var border = new Pen(borderColor, borderWidth) { DashStyle = DashStyle.Custom, DashPattern = DROP_ZONE_DASH_PATTERN })
            {
                graphics.FillPath(fill, path);
                graphics.DrawPath(border, path);
            }

            var diameter = Math.Min(Math.Min(rect.Width, rect.Height) - 4f, iconBaseDiameter);
            if (diameter < 4f) return;

            var r = diameter / 2f;
            var cx = rect.X + (rect.Width / 2f);
            var cy = rect.Y + (rect.Height / 2f);
            var circleRect = new RectangleF(cx - r, cy - r, diameter, diameter);
            var strokeWidth = Math.Max(1.1f, Math.Min(2f, r * 0.24f));
            var arm = r * 0.52f;

            using (var circleFill = new SolidBrush(isActive ? accent : Color.FromArgb(235, 255, 255, 255)))
            using (var circleBorder = new Pen(isActive ? accent : Color.FromArgb(200, accent), strokeWidth))
            using (var plusPen = new Pen(isActive ? Color.White : Color.FromArgb(220, accent), strokeWidth))
            {
                graphics.FillEllipse(circleFill, circleRect);
                if (!isActive) graphics.DrawEllipse(circleBorder, circleRect);

                graphics.DrawLine(plusPen, cx - arm, cy, cx + arm, cy);
                graphics.DrawLine(plusPen, cx, cy - arm, cx, cy + arm);
            }
        }

        private static GraphicsPath CreateDropZonePath(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            var diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
            if (diameter <= 0.5f)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180f, 90f);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270f, 90f);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0f, 90f);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private bool SetDropDestination(DropDestination destination, RectangleF anchorBounds)
        {
            var move = _move;
            if (Equals(move.Destination, destination)) return false;

            move.Destination = destination;
            move.Preview?.Dispose();
            move.Preview = null;
            move.Offset = PointF.Empty;

            if (destination != null)
            {
                var reserveBefore = move.DropZones.Any(zone => zone.Slot == DropZoneSlot.SiblingBefore);
                var reserveAfter = move.DropZones.Any(zone => zone.Slot == DropZoneSlot.SiblingAfter);
                var reserveRight = move.DropZones.Any(zone => zone.Slot == DropZoneSlot.AsChild);
                var preview = RenderTreeImage(new TreeDrawer.MovePreview(
                    destination.Parent,
                    destination.Position,
                    move.Nodes,
                    destination.IsCopy,
                    move.PressedNode,
                    destination.Anchor,
                    reserveBefore,
                    reserveAfter,
                    reserveRight));
                var anchorNode = FindStationaryNode(preview, destination.Anchor);
                if (anchorNode == null)
                {
                    preview.Dispose();
                    move.Destination = null;
                }
                else
                {
                    move.Preview = preview;
                    move.Offset = new PointF(anchorBounds.X - anchorNode.Bounds.X, anchorBounds.Y - anchorNode.Bounds.Y);
                }
            }

            Invalidate();
            return true;
        }

        private void EndMovePress(bool apply)
        {
            var move = _move;
            _move = null;
            move.Preview?.Dispose();
            if (Capture) Capture = false;
            Cursor = Cursors.Default;
            Invalidate();

            if (!apply) return;

            if (!move.Dragged)
            {
                if (move.StartedWithControl) ToggleMark(move.PressedNode);
                return;
            }

            if (move.Destination == null || !CanEdit) return;

            var isCopy = IsControlKeyDown;
            var destination = isCopy == move.Destination.IsCopy
                ? move.Destination
                : ValidateDestination(move, move.Destination.WithCopy(isCopy));
            if (destination == null) return;

            if (destination.IsCopy)
                _state.PasteNodes(destination.Parent, destination.Position, move.Nodes, move.PressedNode);
            else
                _state.MoveNodes(move.Nodes, destination.Parent, destination.Position, move.PressedNode);
        }

        internal enum DropZoneSlot
        {
            SiblingBefore,
            SiblingAfter,
            AsChild,
        }

        internal sealed class DropZone
        {
            internal DropZone(DropZoneSlot slot, RectangleF bounds, DropDestination destination)
            {
                Slot = slot;
                Bounds = bounds;
                Destination = destination;
            }

            public DropZoneSlot Slot { get; }

            public RectangleF Bounds { get; }

            internal DropDestination Destination { get; }
        }

        internal enum DropKind
        {
            AsChild,
            InsertSibling,
        }

        internal sealed class DropDestination : IEquatable<DropDestination>
        {
            public DropDestination(DropKind kind, MenuNode parent, int position, MenuNode anchor, bool isCopy)
            {
                Kind = kind;
                Parent = parent;
                Position = position;
                Anchor = anchor;
                IsCopy = isCopy;
            }

            public DropKind Kind { get; }

            public MenuNode Parent { get; }

            public int Position { get; }

            public MenuNode Anchor { get; }

            public bool IsCopy { get; }

            public DropDestination WithCopy(bool isCopy) =>
                IsCopy == isCopy ? this : new DropDestination(Kind, Parent, Position, Anchor, isCopy);

            public bool Equals(DropDestination other) =>
                other != null
                && Kind == other.Kind
                && ReferenceEquals(Parent, other.Parent)
                && Position == other.Position
                && ReferenceEquals(Anchor, other.Anchor)
                && IsCopy == other.IsCopy;

            public override bool Equals(object obj) => Equals(obj as DropDestination);

            public override int GetHashCode()
            {
                unchecked
                {
                    var hash = (int)Kind;
                    hash = (hash * 397) ^ (Parent != null ? RuntimeHelpers.GetHashCode(Parent) : 0);
                    hash = (hash * 397) ^ Position;
                    hash = (hash * 397) ^ (Anchor != null ? RuntimeHelpers.GetHashCode(Anchor) : 0);
                    hash = (hash * 397) ^ (IsCopy ? 1 : 0);
                    return hash;
                }
            }
        }

        private sealed class MovePress
        {
            private readonly HashSet<MenuNode> _roots;

            public MovePress(Point startClient, MenuNode pressedNode, IReadOnlyList<MenuNode> nodes, bool startedWithControl)
            {
                StartClient = startClient;
                LastClient = startClient;
                PressedNode = pressedNode;
                Nodes = nodes;
                StartedWithControl = startedWithControl;
                _roots = new HashSet<MenuNode>(nodes);
            }

            public Point StartClient { get; }

            public Point LastClient { get; set; }

            public MenuNode PressedNode { get; }

            public IReadOnlyList<MenuNode> Nodes { get; }

            public bool StartedWithControl { get; }

            public bool Dragged { get; set; }

            public MenuNode FocusNode { get; set; }

            public RectangleF FocusBounds { get; set; }

            public IReadOnlyList<DropZone> DropZones { get; set; } = NoDropZones;

            public DropDestination Destination { get; set; }

            public TreeImage Preview { get; set; }

            public PointF Offset { get; set; }

            public bool IsMoved(MenuNode node)
            {
                for (var current = node; current != null; current = current.Parent)
                {
                    if (_roots.Contains(current)) return true;
                }

                return false;
            }
        }
    }
}