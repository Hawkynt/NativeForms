using System.Runtime.CompilerServices;

namespace Hawkynt.NativeForms.Diagrams.WinForms;

/// <summary>Where a flow leads, for code that keeps such a value.</summary>
public enum DiagramFlowDirection { LeftToRight, RightToLeft, TopToBottom, BottomToTop }

/// <summary>The members of the original's diagram data the toolkit's does not carry, under their names.</summary>
public static class DiagramExtensions {
  private static readonly ConditionalWeakTable<DiagramHierarchyNode, StrongBox<int>> _depths = new();

  extension(DiagramElementEventArgs e) {
    /// <summary>What was clicked or hovered: the element, or the object a renderer of the application registered.</summary>
    public object? Subject => e.Element is DiagramArea area ? area.Tag : e.Element;

    /// <summary>The name of the type of <c>Subject</c>.</summary>
    public string ElementTypeName => e.Subject?.GetType().Name ?? "Unknown";
  }

  extension(DiagramHierarchyNode element) {
    /// <summary>How many nodes are above this one, as of the last <c>BuildTree</c>.</summary>
    public int Depth => _depths.TryGetValue(element, out var depth) ? depth.Value : 0;

    /// <summary>A copy of <see cref="DiagramHierarchyNode.Children"/>; assigning a list puts its items there.</summary>
    public List<DiagramHierarchyNode> ChildList {
      get => [.. element.Children];
      set => Replace(element.Children, value);
    }
  }

  extension(DiagramCollection<DiagramHierarchyNode> nodes) {
    /// <summary>
    /// Puts the nodes under the ones their <see cref="DiagramHierarchyNode.ParentId"/> names, says how deep each is, and
    /// returns the last without one, or <see langword="null"/>.
    /// </summary>
    public DiagramHierarchyNode? BuildTree() {
      ArgumentNullException.ThrowIfNull(nodes);
      var byId = new Dictionary<string, DiagramHierarchyNode>();
      foreach (var node in nodes)
        byId[node.Id] = node;

      DiagramHierarchyNode? root = null;
      foreach (var node in nodes) {
        var depth = 0;
        if (string.IsNullOrEmpty(node.ParentId))
          root = node;
        else if (byId.TryGetValue(node.ParentId, out var parent)) {
          if (!parent.Children.Contains(node))
            parent.Children.Add(node);
          depth = parent.Depth + 1;
        }

        _depths.AddOrUpdate(node, new(depth));
      }

      return root;
    }
  }

  extension(DiagramClassNode element) {
    /// <summary>A copy of <see cref="DiagramClassNode.Fields"/>; assigning a list puts its items there.</summary>
    public List<DiagramClassMember> FieldList {
      get => [.. element.Fields];
      set => Replace(element.Fields, value);
    }

    /// <summary>A copy of <see cref="DiagramClassNode.Methods"/>; assigning a list puts its items there.</summary>
    public List<DiagramClassMember> MethodList {
      get => [.. element.Methods];
      set => Replace(element.Methods, value);
    }
  }

  extension(DiagramUseCase element) {
    /// <summary>A copy of <see cref="DiagramUseCase.ExtensionPoints"/>; assigning a list puts its items there.</summary>
    public List<string> ExtensionPointList {
      get => [.. element.ExtensionPoints];
      set => Replace(element.ExtensionPoints, value);
    }
  }

  extension(DiagramComponent element) {
    /// <summary>A copy of <see cref="DiagramComponent.ProvidedInterfaces"/>; assigning a list puts its items there.</summary>
    public List<string> ProvidedInterfaceList {
      get => [.. element.ProvidedInterfaces];
      set => Replace(element.ProvidedInterfaces, value);
    }

    /// <summary>A copy of <see cref="DiagramComponent.RequiredInterfaces"/>; assigning a list puts its items there.</summary>
    public List<string> RequiredInterfaceList {
      get => [.. element.RequiredInterfaces];
      set => Replace(element.RequiredInterfaces, value);
    }
  }

  extension(DiagramDeploymentNode element) {
    /// <summary>A copy of <see cref="DiagramDeploymentNode.ArtifactIds"/>; assigning a list puts its items there.</summary>
    public List<string> ArtifactIdList {
      get => [.. element.ArtifactIds];
      set => Replace(element.ArtifactIds, value);
    }
  }

  extension(DiagramPackage element) {
    /// <summary>A copy of <see cref="DiagramPackage.ContainedElements"/>; assigning a list puts its items there.</summary>
    public List<string> ContainedElementList {
      get => [.. element.ContainedElements];
      set => Replace(element.ContainedElements, value);
    }
  }

  extension(DiagramEntity element) {
    /// <summary>A copy of <see cref="DiagramEntity.Attributes"/>; assigning a list puts its items there.</summary>
    public List<DiagramEntityAttribute> AttributeList {
      get => [.. element.Attributes];
      set => Replace(element.Attributes, value);
    }
  }

  extension(DiagramSetIntersection element) {
    /// <summary>A copy of <see cref="DiagramSetIntersection.SetIds"/>; assigning a list puts its items there.</summary>
    public List<string> SetIdList {
      get => [.. element.SetIds];
      set => Replace(element.SetIds, value);
    }
  }

  extension(DiagramJourneyStage element) {
    /// <summary>A copy of <see cref="DiagramJourneyStage.Actions"/>; assigning a list puts its items there.</summary>
    public List<DiagramJourneyAction> ActionList {
      get => [.. element.Actions];
      set => Replace(element.Actions, value);
    }
  }

  extension(DiagramGitCommit element) {
    /// <summary>A copy of <see cref="DiagramGitCommit.ParentIds"/>; assigning a list puts its items there.</summary>
    public List<string> ParentIdList {
      get => [.. element.ParentIds];
      set => Replace(element.ParentIds, value);
    }
  }

  extension(DiagramSignal element) {
    /// <summary>A copy of <see cref="DiagramSignal.Transitions"/>; assigning a list puts its items there.</summary>
    public List<DiagramSignalTransition> TransitionList {
      get => [.. element.Transitions];
      set => Replace(element.Transitions, value);
    }
  }

  private static void Replace<T>(DiagramCollection<T> items, List<T>? value) where T : notnull {
    var copy = value is null ? [] : value.ToArray();
    items.Clear();
    items.AddRange(copy);
  }
}
