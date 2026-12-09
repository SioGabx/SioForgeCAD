using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Internal;
using Microsoft.Win32;
using SioForgeCAD.Commun;
using SioForgeCAD.Commun.Extensions;
using SioForgeCAD.Commun.Mist.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using static Autodesk.AutoCAD.Windows.OpenFileDialog;
using static SioForgeCAD.Commun.Mist.User32PInvoke;
using Application = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace SioForgeCAD.Forms
{
    public partial class LayoutBar : UserControl
    {
        public enum DuplicatePosition
        {
            Beginning,
            End,
            Before,
            After
        }

        public enum DuplicateOperation
        {
            Move,
            Duplicate
        }

        #region Propriétés et Variables

        public ObservableCollection<LayoutItem> PinnedItems { get; } = new ObservableCollection<LayoutItem>();
        public ObservableCollection<LayoutItem> Items { get; } = new ObservableCollection<LayoutItem>();

        public event EventHandler<LayoutTab> ActiveTabChanged;

        /// <summary>
        /// Empêche la boucle infinie de synchronisation (AutoCAD -> WPF -> AutoCAD).
        /// </summary>
        public bool IsSyncingFromAutoCAD { get; set; }
        /// <summary>
        /// Empêche la boucle infinie de synchronisation (WPF -> AutoCAD -> WPF).
        /// </summary>
        private bool IsSyncingFromWPF = false;

        private System.Windows.Window _ghostWindow;
        private readonly DispatcherTimer _autoScrollTimer;

        private LayoutItem _currentItem;
        private LayoutItem _lastSelectedItem;

        // Variables Drag & Drop
        private Point? _dragStart;
        private bool _isDragging;
        private LayoutItem _dragSource;

        private const double DRAG_THRESHOLD = 35.0;

        public static bool CanLayoutSwitch
        {
            get
            {
                var doc = Generic.GetDocument();
                if (doc?.IsDisposed != false)
                {
                    return false;
                }

                var sysVar = Generic.GetSystemVariable("TRACEMODE");
                if (sysVar != null && (short)sysVar == 2)
                {
                    return false;
                }

                if (doc.Editor.IsQuiescent)
                {
                    return !Utils.IsInBlockEditor();
                }

                return false;
            }
        }

        #endregion

        #region Constructeur & Cycle de vie

        public LayoutBar()
        {
            InitializeComponent();
            LayoutBarRoot.DataContext = this;

            _autoScrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) }; // ~60 FPS

            Loaded += LayoutBar_Loaded;
            Unloaded += LayoutBar_Unloaded;
        }

        private void LayoutBar_Loaded(object sender, RoutedEventArgs e)
        {
            Debug.WriteLine("LayoutBar_Loaded");
            Application.DocumentManager.DocumentActivated += OnDocumentActivated;

            var lm = LayoutManager.Current;
            lm.LayoutSwitched += OnLayoutSwitched;
            lm.LayoutCreated += OnLayoutsChanged;
            lm.LayoutRemoved += OnLayoutsChanged;
            lm.LayoutRenamed += OnLayoutRenamed;

            ActiveTabChanged += LayoutBar_ActiveTabChanged;
            TabScrollViewer.ScrollChanged += TabScrollViewer_ScrollChanged;
            _autoScrollTimer.Tick += AutoScrollTimer_Tick;
            LayoutTab.SelectionChanged += LayoutTab_SelectionChanged;

            ReloadTabs(Application.DocumentManager.MdiActiveDocument);
        }

        private void LayoutBar_Unloaded(object sender, RoutedEventArgs e)
        {
            Debug.WriteLine("LayoutBar_Unloaded");
            Application.DocumentManager.DocumentActivated -= OnDocumentActivated;

            var lm = LayoutManager.Current;
            lm.LayoutSwitched -= OnLayoutSwitched;
            lm.LayoutCreated -= OnLayoutsChanged;
            lm.LayoutRemoved -= OnLayoutsChanged;
            lm.LayoutRenamed -= OnLayoutRenamed;

            ActiveTabChanged -= LayoutBar_ActiveTabChanged;
            TabScrollViewer.ScrollChanged -= TabScrollViewer_ScrollChanged;
            _autoScrollTimer.Tick -= AutoScrollTimer_Tick;
            LayoutTab.SelectionChanged -= LayoutTab_SelectionChanged;
        }

        #endregion

        #region Synchronisation AutoCAD <-> WPF
        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e) => ReloadTabs(e.Document);

        private void OnLayoutsChanged(object sender, LayoutEventArgs e)
        {
            if (!IsSyncingFromWPF)
            {
                ReloadTabs(Application.DocumentManager.MdiActiveDocument);
            }
        }
        private void OnLayoutRenamed(object sender, LayoutRenamedEventArgs e) => ReloadTabs(Application.DocumentManager.MdiActiveDocument);

        private void OnLayoutSwitched(object sender, LayoutEventArgs e)
        {
            if (IsSyncingFromAutoCAD)
            {
                return;
            }

            IsSyncingFromAutoCAD = true;
            try
            {
                var tab = GetVisibleItemsList().FirstOrDefault(t => t.Title == e.Name);
                if (tab != null)
                {
                    SetCurrentTab(tab);
                }
            }
            finally
            {
                IsSyncingFromAutoCAD = false;
            }
        }

        private void LayoutBar_ActiveTabChanged(object sender, LayoutTab e)
        {
            if (IsSyncingFromAutoCAD)
            {
                return;
            }

            using (Generic.GetLock())
            using (var tr = Generic.GetTrans())
            {
                if (LayoutManager.Current.CurrentLayout != e.Title && LayoutManager.Current.LayoutExists(e.Title))
                {
                    LayoutManager.Current.CurrentLayout = e.Title;
                }
                tr.Commit();
            }
        }

        private bool _isSyncSelectionScheduled = false;

        private void LayoutTab_SelectionChanged()
        {
            // Évite la boucle infinie si AutoCAD est déjà en train de mettre à jour le WPF
            if (IsSyncingFromAutoCAD || _isSyncSelectionScheduled)
            {
                return;
            }

            _isSyncSelectionScheduled = true;

            // On utilise le Dispatcher avec ContextIdle pour regrouper (batch) les requêtes.
            // Si 50 onglets changent en même temps, ceci ne sera exécuté qu'une seule fois à la fin.
            Dispatcher.InvokeAsync(() =>
            {
                _isSyncSelectionScheduled = false;
                SyncSelectionToAutoCAD();
            }, DispatcherPriority.ContextIdle);
        }

        private void SyncSelectionToAutoCAD()
        {
            if (IsSyncingFromAutoCAD)
            {
                return;
            }

            var doc = Generic.GetDocument();
            if (doc?.IsDisposed != false)
            {
                return;
            }

            IsSyncingFromWPF = true;
            try
            {
                using (doc.LockDocument())
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    foreach (var tab in GetVisibleItemsList(true).OfType<LayoutTab>().Distinct())
                    {
                        if (GetLayoutFromTab(tr, tab, OpenMode.ForWrite) is Layout layout
                           )
                        {
                            bool ShouldBeTabSelected = tab.IsSelected || tab.IsCurrent;
                            if (layout.TabSelected != ShouldBeTabSelected)
                            {
                                layout.TabSelected = ShouldBeTabSelected;
                            }

                        }
                    }
                    tr.Commit();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Erreur lors de la synchro de sélection vers AutoCAD : {ex.Message}");
            }
            finally
            {
                IsSyncingFromWPF = false;
            }
        }

        private void SyncTabOrderToAutoCAD()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null)
            {
                return;
            }

            IsSyncingFromAutoCAD = true;
            try
            {
                using (doc.LockDocument())
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    int currentOrder = 1;
                    foreach (var item in Items)
                    {
                        if (item is LayoutTab tab)
                        {
                            UpdateLayoutData(tr, tab, currentOrder++, null, true);
                        }
                        else if (item is LayoutGroup group)
                        {
                            foreach (var subTab in group.SubTabs)
                            {
                                UpdateLayoutData(tr, subTab, currentOrder++, group.Title, group.IsExpanded);
                            }
                        }
                    }
                    tr.Commit();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Erreur lors de la synchro : {ex.Message}");
            }
            finally
            {
                IsSyncingFromAutoCAD = false;
            }
        }

        public static Layout GetLayoutFromTab(Transaction tr, LayoutTab tab, OpenMode openMode)
        {
            if (tab.LayoutHandle is string handleStr)
            {
                try
                {
                    long lHandle = (long)Convert.ToUInt64(handleStr, 16);
                    Handle handle = new Handle(lHandle);

                    Database db = Generic.GetDatabase();

                    if (db.TryGetObjectId(handle, out ObjectId layoutId) && !layoutId.IsNull)
                    {
                        return tr.GetObject(layoutId, openMode) as Layout;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Erreur de conversion de Handle : {ex.Message}");
                }
            }
            return null;
        }

        private static void UpdateLayoutData(Transaction tr, LayoutTab tab, int order, string groupName, bool isExpanded)
        {
            if (GetLayoutFromTab(tr, tab, OpenMode.ForWrite) is Layout layout)
            {
                if (layout.TabOrder != order)
                {
                    layout.TabOrder = order;
                }

                layout.SetLayoutUIState(tr, groupName, isExpanded, tab.IsPinned);
            }
        }

        private void ReloadTabs(Document doc)
        {
            if (doc == null)
            {
                return;
            }

            Dispatcher.Invoke(() =>
            {
                Items.Clear();
                PinnedItems.Clear();

                using (doc.LockDocument())
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    var layoutDict = (DBDictionary)tr.GetObject(doc.Database.LayoutDictionaryId, OpenMode.ForRead);
                    var layouts = new List<Layout>();

                    foreach (DBDictionaryEntry entry in layoutDict)
                    {
                        layouts.Add((Layout)tr.GetObject(entry.Value, OpenMode.ForRead));
                    }

                    var activeGroups = new Dictionary<string, LayoutGroup>();

                    foreach (var layout in layouts.OrderBy(l => l.TabOrder))
                    {
                        var uiState = layout.GetLayoutUIState();
                        bool isPinnedUI = uiState?.IsPinned ?? false;

                        var newTab = new LayoutTab
                        {
                            Title = layout.LayoutName,
                            IsModel = layout.ModelType,
                            IsPinned = layout.ModelType || isPinnedUI, // Le model est TOUJOURS épinglé
                            LayoutHandle = layout.Handle.ToString()
                        };

                        if (newTab.IsPinned)
                        {
                            PinnedItems.Add(newTab);
                        }

                        if (!newTab.IsModel)
                        {
                            string groupName = uiState?.GroupName;
                            bool isExpanded = uiState?.IsExpanded ?? true;

                            if (!string.IsNullOrEmpty(groupName))
                            {
                                if (!activeGroups.TryGetValue(groupName, out LayoutGroup group))
                                {
                                    group = new LayoutGroup { Title = groupName, IsExpanded = isExpanded };
                                    activeGroups[groupName] = group;
                                    Items.Add(group);
                                }
                                group.Add(newTab);
                            }
                            else
                            {
                                Items.Add(newTab);
                            }
                        }

                        if (layout.LayoutName == LayoutManager.Current.CurrentLayout)
                        {
                            IsSyncingFromAutoCAD = true;
                            SetCurrentTab(newTab);
                            IsSyncingFromAutoCAD = false;
                        }
                    }
                    tr.Commit();
                }
            });
        }

        private static void ExpandLayoutItemGroup(LayoutItem item, bool IsExpanded)
        {
            if (item is LayoutGroup gp)
            {
                gp.IsExpanded = IsExpanded;
            }
        }

        private bool TryCreateNewLayout(string title)
        {
            if (IsSyncingFromAutoCAD)
            {
                return false;
            }

            using (Generic.GetLock())
            using (var tr = Generic.GetTrans())
            {
                if (!LayoutManager.Current.LayoutExists(title))
                {
                    var id = LayoutManager.Current.CreateLayout(title);
                    LayoutManager.Current.SetCurrentLayoutId(id);
                    tr.Commit();
                    return true;
                }
            }
            return false;
        }

        #endregion

        #region Interactions & Sélection

        private void Item_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is LayoutItem clickedItem)
            {
                _dragStart = e.GetPosition(this);
                Debug.WriteLine("_dragStart to " + _dragStart.ToString());
                _dragSource = GetTabFromRegularList(clickedItem);
                _isDragging = false;
            }
        }

        private void Item_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!CanLayoutSwitch)
            {
                return;
            }

            if (!_isDragging && _dragSource != null)
            {
                bool isCtrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                bool isShift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

                HandleSelection(_dragSource, isCtrl, isShift);
            }

            _dragSource = null;
            _isDragging = false;
        }

        private void HandleSelection(LayoutItem targetItem, bool isCtrl, bool isShift)
        {
            // Toggle d'un groupe (Expand/Collapse)
            if (targetItem is LayoutGroup group && !isCtrl && !isShift)
            {
                group.IsExpanded = !group.IsExpanded;
                SyncTabOrderToAutoCAD();
                ScrollToItem(group);
                return;
            }

            // Sélection multiple via SHIFT
            if (isShift && _lastSelectedItem != null)
            {
                var flatList = GetVisibleItemsList(false);
                int startIndex = flatList.IndexOf(_lastSelectedItem);
                int endIndex = flatList.IndexOf(targetItem);

                if (startIndex != -1 && endIndex != -1)
                {
                    ClearSelection();
                    int min = Math.Min(startIndex, endIndex);
                    int max = Math.Max(startIndex, endIndex);

                    for (int i = min; i <= max; i++)
                    {
                        flatList[i].IsSelected = true;
                    }
                }
            }
            // Sélection multiple via CTRL
            else if (isCtrl)
            {
                targetItem.IsSelected = !targetItem.IsSelected;

                if (targetItem is LayoutGroup gp)
                {
                    foreach (var subTab in gp.SubTabs)
                    {
                        subTab.IsSelected = gp.IsSelected;
                    }
                }
                _lastSelectedItem = targetItem.IsSelected ? targetItem : null;
            }
            // Sélection simple
            else
            {
                ClearSelection();
                targetItem.IsSelected = true;
                SetCurrentItem(targetItem);
                _lastSelectedItem = targetItem;
            }
        }

        public void SetCurrentTab(LayoutItem item) => SetCurrentItem(item);

        private void SetCurrentItem(LayoutItem item)
        {
            if (_currentItem != null)
            {
                _currentItem.IsCurrent = false;
            }

            item = GetTabFromRegularList(item);
            _currentItem = item;
            _lastSelectedItem = item;

            if (_currentItem != null)
            {
                _currentItem.IsCurrent = true;
                ScrollToItem(item);

                if (item is LayoutTab selectedTab && !IsSyncingFromAutoCAD)
                {
                    ActiveTabChanged?.Invoke(this, selectedTab);
                }
            }
            ClearSelection();
        }

        private LayoutItem GetTabFromRegularList(LayoutItem item)
        {
            if (item is LayoutTab itemTab)
            {
                var RegularItemsList = GetVisibleItemsList(false);
                return RegularItemsList.Where(t => t.Title == item.Title).DefaultIfEmpty(item).First();
            }
            return item;
        }

        private void ClearSelection()
        {
            //Debug.WriteLine("ClearSelection");
            foreach (var item in PinnedItems)
            {
                item.IsSelected = false;
            }

            foreach (var item in Items)
            {
                item.IsSelected = false;
                if (item is LayoutGroup group)
                {
                    foreach (var subTab in group.SubTabs)
                    {
                        subTab.IsSelected = false;
                    }
                }
            }
        }

        private void SetSelection(IEnumerable<LayoutTab> layoutTabs)
        {
            var visibleTabs = GetVisibleItemsList(true);
            var filteredTabs = visibleTabs
                .Distinct()
                .Where(visibleTab => layoutTabs.Any(targetTab => targetTab.Title == visibleTab.Title));
            filteredTabs.ForEach(t =>
            {
                if (!t.IsCurrent)
                {
                    t.IsSelected = true;
                }
            });
        }

        private List<LayoutItem> GetVisibleItemsList(bool IncludePinnedItems = true)
        {
            List<LayoutItem> list = new List<LayoutItem>(IncludePinnedItems ? PinnedItems.ToList() : new List<LayoutItem>());
            foreach (var item in Items)
            {
                list.Add(item);
                if (item is LayoutGroup group)
                {
                    list.AddRange(group.SubTabs);
                }
            }
            return list;
        }

        public List<LayoutTab> GetSelectedTabs()
        {
            return GetVisibleItemsList(true)
                    .OfType<LayoutTab>()
                    .Where(tab => tab.IsSelected).Distinct()
                    .ToList();
        }


        private static string GenerateUniqueLayoutName(string baseName)
        {
            if (!LayoutManager.Current.LayoutExists(baseName))
            {
                return baseName;
            }

            int counter = 1;
            string newName;

            do
            {
                newName = $"{baseName} ({counter})";
                counter++;
            }
            while (LayoutManager.Current.LayoutExists(newName));

            return newName;
        }

        private string GenerateUniqueGroupName(string baseName)
        {
            if (!Items.OfType<LayoutGroup>().Any(g => g.Title == baseName))
            {
                return baseName;
            }

            int counter = 1;
            string newName;

            do
            {
                newName = $"{baseName} ({counter})";
                counter++;
            }
            while (Items.OfType<LayoutGroup>().Any(g => g.Title == newName));

            return newName;
        }

        private void RenameGroup(List<LayoutGroup> targetGroups)
        {
            if (targetGroups.Count == 0)
            {
                return;
            }

            var oldNames = targetGroups.ConvertAll(g => g.Title);

            var renameResults = ProcessRenamingUI(oldNames, "le groupe");
            if (renameResults.Count == 0)
            {
                return;
            }

            bool hasChanges = false;

            foreach (var item in renameResults)
            {
                var groupToRename = targetGroups.FirstOrDefault(g => g.Title == item.Original);
                if (groupToRename != null)
                {
                    bool nameExists = Items.OfType<LayoutGroup>().Any(g => g != groupToRename && g.Title.Equals(item.Renamed, StringComparison.OrdinalIgnoreCase));

                    groupToRename.Title = nameExists ? GenerateUniqueGroupName(item.Renamed) : item.Renamed;
                    hasChanges = true;
                }
            }

            if (hasChanges)
            {
                // La méthode SyncTabOrderToAutoCAD va automatiquement parcourir les onglets 
                // du groupe et mettre à jour leurs XData avec le nouveau group.Title
                SyncTabOrderToAutoCAD();
                ClearSelection();
            }
        }
        private void InsertDuplicatedItems(List<LayoutItem> newItems, DuplicatePosition pos, LayoutItem targetItem)
        {
            int insertIndex = 0;
            LayoutGroup targetGroup = null;

            // Définir la cible de base
            if (targetItem is LayoutTab tab && tab.IsInGroup)
            {
                targetGroup = tab.ParentGroup;
            }
            else if (targetItem is LayoutGroup lg) // Ajout : supporte la cible dynamique du menu
            {
                // Uniquement si on insère À L'INTÉRIEUR du groupe.
                // Si la position est Before ou After, la cible est la racine (donc targetGroup reste null).
                if (pos == DuplicatePosition.Beginning || pos == DuplicatePosition.End)
                {
                    targetGroup = lg;
                }
            }

            // Calculer l'index d'insertion
            switch (pos)
            {
                case DuplicatePosition.Beginning:
                    insertIndex = 0;
                    break;

                case DuplicatePosition.End:
                    insertIndex = targetGroup != null ? targetGroup.SubTabs.Count : Items.Count;
                    break;

                case DuplicatePosition.Before:
                case DuplicatePosition.After:
                    int offset = pos == DuplicatePosition.After ? 1 : 0;
                    if (targetGroup != null)
                    {
                        insertIndex = targetGroup.IndexOf(targetItem as LayoutTab) + offset;
                    }
                    else
                    {
                        insertIndex = targetItem != null ? Items.IndexOf(targetItem) + offset : Items.Count;
                    }
                    break;
            }

            if (insertIndex < 0)
            {
                insertIndex = targetGroup != null ? targetGroup.SubTabs.Count : Items.Count;
            }

            InsertItems(newItems, targetGroup, insertIndex);
        }

        private static LayoutTab DuplicateSingleTab(Transaction tr, LayoutTab originalTab) // <--- Ajout Transaction
        {
            string newName = GenerateUniqueLayoutName(originalTab.Title);
            LayoutManager.Current.CloneLayout(originalTab.Title, newName, 0);

            var newLayoutId = LayoutManager.Current.GetLayoutId(newName);
            var layout = tr.GetObject(newLayoutId, OpenMode.ForRead) as Layout; // <--- Lecture du Layout

            return new LayoutTab
            {
                Title = newName,
                IsModel = false,
                IsPinned = false,
                LayoutHandle = layout.Handle.ToString() // <--- Ajout du Handle
            };
        }

        private static List<(string Original, string Renamed)> ProcessRenamingUI(List<string> oldNames, string typeNameStr)
        {
            var results = new List<(string Original, string Renamed)>();
            if (oldNames == null || oldNames.Count == 0)
            {
                return results;
            }

            // --- CAS 1 : Un seul élément sélectionné (InputDialogBox) ---
            if (oldNames.Count == 1)
            {
                string oldName = oldNames[0];
                bool isNameValid = false;

                while (!isNameValid)
                {
                    using (Forms.InputDialogBox dialogBox = new Forms.InputDialogBox())
                    {
                        dialogBox.SetUserInputPlaceholder(oldName);
                        dialogBox.SetPrompt($"Indiquez un nouveau nom pour {typeNameStr} \"{oldName}\"");
                        dialogBox.SetCursorAtEnd();

                        if (dialogBox.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                        {
                            break;
                        }

                        string newName = dialogBox.GetUserInput();

                        if (string.IsNullOrWhiteSpace(newName))
                        {
                            Generic.GetEditor().WriteMessage("\nImpossible de définir un nom vide.");
                            continue; // Relance la boucle
                        }

                        newName = SymbolUtilityServices.RepairSymbolName(newName, false);

                        // On ajoute aux résultats seulement si le nom a vraiment changé
                        if (!string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase))
                        {
                            results.Add((oldName, newName));
                        }

                        isNameValid = true;
                    }
                }
            }
            // --- CAS 2 : Plusieurs éléments sélectionnés (RenameDialog) ---
            else
            {
                using (var renameForm = new RenameDialog(oldNames, (original, transformed) =>
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(transformed)) { return original; }
                        return SymbolUtilityServices.RepairSymbolName(transformed, false);
                    }
                    catch
                    {
                        return transformed;
                    }
                })
                {
                    Text = $"Renommer les {typeNameStr.Split(' ').Last()}s",
                })
                {
                    renameForm.UpdateMessage($"Les noms peuvent contenir jusqu'à 255 caractères et inclure des lettres, des chiffres, des espaces et plusieurs caractères spéciaux.\nIls ne peuvent pas contenir les caractères suivants : {"< > / \\ “ : ; ? * | = ‘".Replace(' ', '\u00A0')}");

                    if (Autodesk.AutoCAD.ApplicationServices.Application.ShowModalDialog(renameForm) == System.Windows.Forms.DialogResult.OK)
                    {
                        var dialogResults = renameForm.GetRenamingResults();
                        foreach (var item in dialogResults)
                        {
                            if (!string.Equals(item.Original, item.Renamed, StringComparison.OrdinalIgnoreCase))
                            {
                                results.Add((item.Original, item.Renamed));
                            }
                        }
                    }
                }
            }

            return results;
        }

        #endregion

        #region Drag & Drop

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (!_isDragging && _dragSource != null && e.LeftButton == MouseButtonState.Pressed && _dragStart is Point dragStart)
            {
                Point currentPos = e.GetPosition(this);
                Vector diff = dragStart - currentPos;
                Debug.WriteLine("check _dragStart + current pos " + currentPos);
                if (Math.Abs(diff.X) > DRAG_THRESHOLD || Math.Abs(diff.Y) > DRAG_THRESHOLD)
                {
                    _isDragging = true;

                    if (!_dragSource.IsSelected)
                    {
                        ClearSelection();
                        _dragSource.IsSelected = true;
                        _lastSelectedItem = _dragSource;
                    }

                    var selectedItems = GetVisibleItemsList(false)
                        .Where(i => i.IsSelected && !(i is LayoutTab tab && tab.ParentGroup?.IsSelected == true))
                        .ToList();
                    //Close all groups for preview
                    selectedItems.ForEach(t => ExpandLayoutItemGroup(t, false));

                    Debug.WriteLine("CreatePreviewWindow");
                    CreatePreviewWindow(selectedItems);
                    _autoScrollTimer.Start();

                    DragDrop.DoDragDrop(this, new DataObject("SelectedItems", selectedItems), DragDropEffects.Move);

                    DragDropEnd();
                    _autoScrollTimer.Stop();
                }
            }
        }

        protected override void OnGiveFeedback(GiveFeedbackEventArgs e)
        {
            base.OnGiveFeedback(e);
            if (_ghostWindow != null && _isDragging)
            {
                Win32Point w32Mouse = new Win32Point();
                GetCursorPos(ref w32Mouse);

                _ghostWindow.Left = w32Mouse.X + 5;
                _ghostWindow.Top = w32Mouse.Y + 5;

                e.UseDefaultCursors = true;
                e.Handled = true;
            }
        }

        protected override void OnDragOver(DragEventArgs e)
        {
            Debug.WriteLine("OnDragOver");
            base.OnDragOver(e);
            if (!_isDragging)
            {
                return;
            }

            Debug.WriteLine("OnDragOver and _isDragging");
            var sourceItem = (e.Data.GetData("SelectedItems") as List<LayoutItem>)?.FirstOrDefault() ?? _dragSource;
            if (sourceItem == null)
            {
                return;
            }

            var targetElement = e.OriginalSource as FrameworkElement;
            var targetContainer = targetElement.GetVisualParent<ContentPresenter>();

            if (targetContainer?.DataContext is LayoutItem targetItem)
            {
                if (targetItem == sourceItem)
                {
                    return;
                }

                if (sourceItem is LayoutGroup lg)
                {
                    lg.IsExpanded = false;
                }

                LayoutGroup targetGrp = targetItem as LayoutGroup;
                if (targetItem is LayoutTab tTab && tTab.IsInGroup)
                {
                    targetGrp = tTab.ParentGroup;
                }

                if (targetGrp != null && sourceItem is LayoutTab sTab && sourceItem != targetItem)
                {
                    // --- CAS 1 : Déplacement vers ou à l'intérieur d'un GROUPE ---
                    if (!targetGrp.Contains(sTab))
                    {
                        // A. Si l'onglet source n'appartient pas encore à ce groupe (entrée dans un groupe)
                        var placementTarget = (targetItem is LayoutGroup ? targetContainer : VisualTreeHelper.GetParent(targetContainer).GetVisualParent<ContentPresenter>()) ?? targetContainer;
                        ShowDragIndicator(placementTarget, -12, (placementTarget.ActualHeight / 2) + 4, -90, PlacementMode.Relative);
                    }
                    else if (targetItem is LayoutGroup)
                    {
                        // B. Si on survole l'en-tête du groupe lui-même
                        var firstTabItem = targetGrp.SubTabs.FirstOrDefault();
                        if (firstTabItem != null)
                        {
                            var firstTabContainer = targetContainer.GetVisualContainerFromItem(firstTabItem);
                            ShowDragIndicator(firstTabContainer ?? targetContainer, -5, -2, 0);
                        }
                    }
                    else if (targetItem is LayoutTab targetTabInside)
                    {
                        // C. Réorganisation à l'intérieur du même groupe
                        int baseIndex = targetGrp.IndexOf(targetTabInside);
                        int sourceIndex = targetGrp.IndexOf(sTab);
                        CalculateInsertionIndex(e, targetContainer, baseIndex, out bool isRightHalf);

                        if ((!isRightHalf && sourceIndex == baseIndex - 1) || (isRightHalf && sourceIndex == baseIndex + 1))
                        {
                            var sourceTabContainer = VisualTreeHelper.GetParent(targetContainer).GetVisualContainerFromItem(sTab);
                            if (sourceTabContainer != null)
                            {
                                ShowDragIndicator(sourceTabContainer, sourceTabContainer.ActualWidth / 2, -2, 0);
                            }
                        }
                        else
                        {
                            ShowDragIndicator(targetContainer, isRightHalf ? targetContainer.ActualWidth - 5 : -5, -2, 0);
                        }
                    }
                }
                // --- CAS 2 : Déplacement entre éléments de la LISTE PRINCIPALE (Hors groupes) ---
                else if (Items.Contains(targetItem) && targetItem != sourceItem)
                {
                    int baseIndex = Items.IndexOf(targetItem);
                    int sourceIndex = Items.IndexOf(sourceItem);
                    CalculateInsertionIndex(e, targetContainer, baseIndex, out bool isRightHalf);

                    if ((!isRightHalf && sourceIndex == baseIndex - 1) || (isRightHalf && sourceIndex == baseIndex + 1))
                    {
                        var sourceTabContainer = VisualTreeHelper.GetParent(targetContainer).GetVisualContainerFromItem(sourceItem);
                        if (sourceTabContainer != null)
                        {
                            ShowDragIndicator(sourceTabContainer, sourceTabContainer.ActualWidth / 2, -2, 0);
                        }
                    }
                    else
                    {
                        ShowDragIndicator(targetContainer, isRightHalf ? targetContainer.ActualWidth - 5 : -5, -2, 0);
                    }
                }
            }
        }

        protected override void OnDragLeave(DragEventArgs e)
        {
            base.OnDragLeave(e);
            DragIndicator.IsOpen = false;
        }

        protected override void OnDrop(DragEventArgs e)
        {
            Debug.WriteLine("OnDrop");
            base.OnDrop(e);

            if (!(e.Data.GetData("SelectedItems") is List<LayoutItem> sourceItems) || sourceItems.Count == 0)
            {
                return;
            }

            DragDropEnd();
            try
            {
                var targetElement = e.OriginalSource as FrameworkElement;
                var targetContainer = targetElement.GetVisualParent<ContentPresenter>();
                var targetParentContainer = targetContainer.GetVisualParent<ContentPresenter>();

                if (targetContainer?.DataContext is LayoutItem targetItem)
                {
                    if (sourceItems.Contains(targetItem))
                    {
                        return;
                    }

                    LayoutGroup targetGrp = targetParentContainer?.DataContext as LayoutGroup ?? targetContainer.DataContext as LayoutGroup;
                    int insertIndex = 0;
                    LayoutGroup targetGroupDest = null;

                    // 1. Définition du parent cible et calcul de l'index brut
                    if (targetGrp != null)
                    {
                        targetGroupDest = targetGrp;
                        if (!targetGrp.Contains(targetItem as LayoutTab))
                        {
                            insertIndex = 0;
                        }
                        else if (targetItem is LayoutTab tTab)
                        {
                            insertIndex = CalculateInsertionIndex(e, targetContainer, targetGrp.IndexOf(tTab), out _);
                        }
                        else if (targetItem is LayoutGroup)
                        {
                            insertIndex = 0;
                        }
                    }
                    else
                    {
                        insertIndex = CalculateInsertionIndex(e, targetContainer, Items.IndexOf(targetItem), out _);
                    }

                    // 2. Compensation des index (si on retire des éléments placés AVANT l'index cible)
                    if (targetGroupDest != null)
                    {
                        insertIndex -= sourceItems.Count(s => s is LayoutTab t && t.ParentGroup == targetGroupDest && targetGroupDest.IndexOf(t) < insertIndex);
                    }
                    else
                    {
                        insertIndex -= sourceItems.Count(s => Items.Contains(s) && Items.IndexOf(s) < insertIndex);
                    }

                    insertIndex = Math.Max(0, insertIndex);

                    // 3. Suppression
                    var itemsToProcess = sourceItems.Where(i => !(i is LayoutTab t && sourceItems.Contains(t.ParentGroup))).ToList();
                    foreach (var item in itemsToProcess)
                    {
                        RemoveFromAll(item, true, false);
                    }

                    // 4. Réinsertion mutualisée 🚀
                    InsertItems(itemsToProcess, targetGroupDest, insertIndex);
                }
            }
            finally
            {
                ClearSelection();
                SyncTabOrderToAutoCAD();
                _dragSource = null;
                _isDragging = false;
            }
        }

        private void RemoveFromAll(LayoutItem item, bool RemoveFromRegulars, bool RemoveFromPinneds)
        {
            if (RemoveFromRegulars)
            {
                Items.Remove(item);
            }

            if (RemoveFromPinneds)
            {
                PinnedItems.Remove(item);
            }

            if (item is LayoutTab tab && tab.ParentGroup != null)
            {
                tab.ParentGroup.Remove(tab);
            }
        }

        private static int CalculateInsertionIndex(DragEventArgs e, FrameworkElement targetContainer, int currentItemIndex, out bool isRightHalf)
        {
            isRightHalf = false;
            if (currentItemIndex < 0)
            {
                currentItemIndex = 0;
            }

            if (targetContainer != null)
            {
                isRightHalf = e.GetPosition(targetContainer).X > targetContainer.ActualWidth / 2;
                if (isRightHalf)
                {
                    currentItemIndex++;
                }
            }
            return currentItemIndex;
        }

        private void InsertItems(List<LayoutItem> itemsToInsert, LayoutGroup targetGroup, int startIndex)
        {
            int subTabInsertCount = 0;
            int rootInsertCount = 0;

            // Calcul de l'index de base à la racine.
            // Si on dépose dans un groupe cible, les groupes déplacés (qui ne peuvent pas être imbriqués) 
            // iront se placer juste après ce groupe cible à la racine.
            // Sinon, on utilise simplement le startIndex prévu pour la racine.
            int baseRootIndex = targetGroup != null ? Items.IndexOf(targetGroup) + 1 : startIndex;
            if (baseRootIndex <= 0 && targetGroup != null)
            {
                baseRootIndex = Items.Count; // Sécurité si le targetGroup n'est pas trouvé
            }

            foreach (var item in itemsToInsert)
            {
                // Règle métier : Si on cible un groupe ET que l'élément est un onglet
                if (targetGroup != null && item is LayoutTab tab)
                {
                    // On utilise un compteur dédié pour les onglets insérés dans le groupe
                    int index = Math.Min(startIndex + subTabInsertCount, targetGroup.SubTabs.Count);
                    targetGroup.Insert(index, tab);
                    subTabInsertCount++;
                }
                else
                {
                    // Insertion à la racine (Items) : 
                    // Soit targetGroup est null, soit l'élément est un LayoutGroup qui est rejeté du sous-groupe.
                    int index = Math.Min(baseRootIndex + rootInsertCount, Items.Count);
                    Items.Insert(index, item);
                    rootInsertCount++;
                }
            }
        }

        protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnPreviewMouseLeftButtonUp(e);
            DragDropEnd();
        }

        #endregion

        #region Drag & Drop Visuals (Fenêtre fantôme & Timer)

        private void CreatePreviewWindow(List<LayoutItem> selectedItems)
        {
            if (selectedItems == null || selectedItems.Count == 0)
            {
                return;
            }

            var factory = new FrameworkElementFactory(typeof(StackPanel));
            factory.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

            var previewItemsControl = new ItemsControl
            {
                Margin = new Thickness(10, 0, 0, 0),
                ItemsSource = selectedItems,
                ItemsPanel = new ItemsPanelTemplate(factory),
                ItemContainerStyle = TabItemsControl.ItemContainerStyle
            };

            _ghostWindow = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                Topmost = true,
                IsHitTestVisible = false,
                SizeToContent = SizeToContent.WidthAndHeight,
                Resources = this.Resources,
                Content = new Border
                {
                    Opacity = 0.85,
                    Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, Opacity = 0.5, Direction = 270 },
                    Child = previewItemsControl
                }
            };
            _ghostWindow.Show();
        }

        private void DragDropEnd()
        {
            Debug.WriteLine("DragDropEnd");
            DragIndicator.IsOpen = false;
            if (_ghostWindow != null)
            {
                try { _ghostWindow.Close(); } catch { } finally { _ghostWindow = null; }
            }
        }

        private void ShowDragIndicator(UIElement placementTarget, double hOffset, double vOffset, double rotation, PlacementMode mode = PlacementMode.Top)
        {
            DragIndicator.RenderTransformOrigin = new Point(0.5, 0.5);
            DragIndicator.RenderTransform = new RotateTransform(rotation);
            DragIndicator.PlacementTarget = placementTarget;
            DragIndicator.Placement = mode;
            DragIndicator.HorizontalOffset = hOffset;
            DragIndicator.VerticalOffset = vOffset;
            DragIndicator.IsOpen = true;
        }

        private void AutoScrollTimer_Tick(object sender, EventArgs e)
        {
            if (!_isDragging || TabScrollViewer == null || PinnedControl == null || PresentationSource.FromVisual(this) == null)
            {
                return;
            }

            Win32Point w32Mouse = new Win32Point();
            GetCursorPos(ref w32Mouse);
            Point mousePos = this.PointFromScreen(new Point(w32Mouse.X, w32Mouse.Y));

            const double scrollTolerance = 80.0;
            double leftVisibleEdge = PinnedControl.ActualWidth;
            double rightVisibleEdge = leftVisibleEdge + TabScrollViewer.ActualWidth;

            double dist = 0;
            bool scrollLeft = false;

            if (mousePos.X < leftVisibleEdge + scrollTolerance)
            {
                dist += mousePos.X - leftVisibleEdge;
                scrollLeft = true;
            }
            else if (mousePos.X > rightVisibleEdge - scrollTolerance)
            {
                dist += rightVisibleEdge - mousePos.X;
            }

            if (dist != 0)
            {
                double intensity = Math.Pow((1.0 - (dist / scrollTolerance)).Clamp(0, 1), 2);
                double step = 2.0 + (13.0 * intensity); // entre 2.0 et 15.0

                TabScrollViewer.ScrollToHorizontalOffset(TabScrollViewer.HorizontalOffset + (scrollLeft ? -step : step));
            }
        }
        #endregion

        #region UI Events & Scrolling

        private void ScrollToItem(LayoutItem item)
        {
            if (item == null || (item is LayoutTab tab && tab.IsPinned))
            {
                return;
            }

            Dispatcher.InvokeAsync(() =>
            {
                var container = TabItemsControl.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement
                                ?? TabItemsControl.GetVisualContainerFromItem(item);

                if (container != null)
                {
                    ScrollTabIntoView(container);
                }
            }, DispatcherPriority.Loaded);
        }

        private void ScrollTabIntoView(FrameworkElement container)
        {
            if (container == null || TabScrollViewer == null || PinnedControl == null)
            {
                return;
            }

            try
            {
                GeneralTransform transform = container.TransformToAncestor(TabItemsControl);
                Point itemPos = transform.Transform(new Point(0, 0));

                double itemExtentX = PinnedControl.ActualWidth + itemPos.X;
                double itemExtentRight = itemExtentX + container.ActualWidth;
                double visibleLeft = TabScrollViewer.HorizontalOffset + PinnedControl.ActualWidth;
                double visibleRight = TabScrollViewer.HorizontalOffset + TabScrollViewer.ViewportWidth;
                double visibleWidth = visibleRight - visibleLeft;

                if (container.ActualWidth > visibleWidth || itemExtentX < visibleLeft)
                {
                    TabScrollViewer.ScrollToHorizontalOffset(itemExtentX - PinnedControl.ActualWidth);
                }
                else if (itemExtentRight > visibleRight)
                {
                    TabScrollViewer.ScrollToHorizontalOffset(itemExtentRight - TabScrollViewer.ViewportWidth);
                }
            }
            catch (InvalidOperationException) { }
        }

        private void TabScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            OverflowToggle.Visibility = TabScrollViewer.ScrollableWidth > 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        }

        private void TabScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Calculate the target position
            double scrollStep = e.Delta * -2.5;
            double targetOffset = TabScrollViewer.HorizontalOffset + scrollStep;

            targetOffset = Math.Max(0, Math.Min(targetOffset, TabScrollViewer.ScrollableWidth));

            DoubleAnimation scrollAnimation = new DoubleAnimation
            {
                From = TabScrollViewer.HorizontalOffset,
                To = targetOffset,
                Duration = TimeSpan.FromMilliseconds(200),
                // QuadraticEase makes the start/stop feel natural rather than robotic
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            // We use BeginAnimation on a dummy dependency property
            TabScrollViewer.BeginAnimation(ScrollHelper.HorizontalOffsetProperty, scrollAnimation);

            e.Handled = true;
        }

        private void OverflowMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (!CanLayoutSwitch) return;

            // 1. Empêche le clic de remonter au parent (ce qui fermerait le sous-menu)
            e.Handled = true;

            // 2. On utilise LayoutItem pour gérer aussi bien les LayoutTab que les LayoutGroup
            if ((sender as MenuItem)?.DataContext is LayoutItem clickedItem)
            {
                bool isCtrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                bool isShift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

                // 3. Maintient le menu ouvert si on fait une sélection multiple
                if (sender is MenuItem menuItem)
                {
                    menuItem.StaysOpenOnClick = isCtrl || isShift;
                }

                // 4. On délègue à votre méthode existante
                HandleSelection(clickedItem, isCtrl, isShift);

                // 5. Ferme le menu principal uniquement sur un clic simple
                if (!isCtrl && !isShift)
                {
                    OverflowToggle.IsChecked = false;
                }else  if (isCtrl || isShift)
                {
                    OverflowToggle.IsChecked = true;
                }
            }
        }

        private void ExecuteLayoutCreation(string sourceFile, string templateName, string PreferedName, bool isFallbackEnabled)
        {
            if (IsSyncingFromAutoCAD)
            {
                return;
            }

            string targetName = GenerateUniqueLayoutName(PreferedName ?? "Présentation");

            // Tentative de création via gabarit
            if (!string.IsNullOrEmpty(sourceFile) && LayoutManager.Current.CreateLayoutFromTemplate(sourceFile, templateName, targetName))
            {
                if (!LayoutManager.Current.LayoutExists(targetName))
                {
                    return;
                }

                using (Generic.GetLock())
                {
                    try
                    {
                        LayoutManager.Current.CurrentLayout = targetName;
                        TabScrollViewer.ScrollToRightEnd();
                        Generic.WriteMessage($"Présentation '{targetName}' importée avec succès.");
                        ReloadTabs(Generic.GetDocument());
                    }
                    catch (Exception ex)
                    {
                        Generic.WriteMessage($"Erreur lors de l'activation : {ex.Message}");
                    }
                }
            }
            // Comportement de secours (Fallback) uniquement si demandé
            else if (isFallbackEnabled)
            {
                if (TryCreateNewLayout($"Présentation_{DateTime.Now.Ticks}"))
                {
                    TabScrollViewer.ScrollToRightEnd();
                    ClearSelection();
                }
            }
        }

        public static void CreateNewFromTemplate()
        {
            var FileName = PromptFileSelection(Path.GetDirectoryName(Generic.GetDatabase().Filename));
            var LayoutNames = LayoutManager.Current.GetLayoutNamesFromFile(FileName);
            if (LayoutNames.Count == 0) { return; }
            var SelectLayoutsToImport = new ComboboxDialog(LayoutNames, $"Présentation dans le fichier \"{Path.GetFileName(FileName)}\"", false)
            {
                Text = "Selectionnez les présentations à importer dans le dessin"
            };
            if (Autodesk.AutoCAD.ApplicationServices.Application.ShowModalDialog(SelectLayoutsToImport) == System.Windows.Forms.DialogResult.OK)
            {
                List<string> SelectedLayouts = SelectLayoutsToImport.GetSelectedItems();
                for (int i = 0; i < SelectedLayouts.Count; i++)
                {
                    string selectedLayout = SelectedLayouts[i];
                    if (!string.IsNullOrEmpty(selectedLayout))
                    {
                        LayoutManager.Current.CreateLayoutFromTemplate(FileName, selectedLayout, GenerateUniqueLayoutName(selectedLayout), LayoutManager.Current.LayoutCount);
                    }
                }
            }
        }

        private void AddBtn_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button btn))
            {
                return;
            }

            ContextMenu cm = new ContextMenu();

            // --- 1. Menu : Créer nouveau (vierge) ---
            MenuItem newEmptyItem = new MenuItem { Header = "Présentation vierge" };
            newEmptyItem.Click += (s, args) => ExecuteLayoutCreation(Settings.EmptyLayoutGabaritFile, Settings.EmptyLayoutGabaritPresentationName, null, true); // Fallback activé ici
            cm.Items.Add(newEmptyItem);

            MenuItem TemplateItem = new MenuItem { Header = "Depuis un autre dessin" };
            TemplateItem.Click += (s, args) => CreateNewFromTemplate();
            cm.Items.Add(TemplateItem);

            // --- 2. Menu : À partir d'un gabarit ---
            MenuItem predefinedTemplateItem = new MenuItem { Header = "À partir du gabarit prédéfini" };
            BuildLayoutSubMenu(predefinedTemplateItem, Settings.GabaritFile, (selectedName) => ExecuteLayoutCreation(Settings.GabaritFile, selectedName, selectedName, false));
            cm.Items.Add(predefinedTemplateItem);

            cm.PlacementTarget = btn;
            cm.Placement = PlacementMode.Bottom;
            cm.IsOpen = true;
        }

        private void AddBtn_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!(sender is Button btn))
            {
                return;
            }

            ContextMenu cm = new ContextMenu();

            string PromptGabaritInitialDir = Registries.GetValue<string>($@"{HostApplicationServices.Current.UserRegistryProductRootKey}\Profiles\{Application.GetSystemVariable("CPROFILE")}\General\", "TemplatePath")?.ToString();
            // 1. Paramètres Présentation vierge
            MenuItem settingsItem = new MenuItem { Header = "Paramètres Présentation vierge" };

            // Sous-menu A : Choisir fichier
            string currentViergeFile = Settings.EmptyLayoutGabaritFile;
            MenuItem chooseFile = new MenuItem
            {
                Header = string.IsNullOrEmpty(currentViergeFile) ? "Choisir un gabarit..." : $"Gabarit séléctionné : {Path.GetFileName(currentViergeFile)}"
            };
            chooseFile.Click += (s, args) =>
            {
                var IntialDir = Settings.EmptyLayoutGabaritFile;
                if (string.IsNullOrEmpty(IntialDir) || !File.Exists(IntialDir))
                {
                    IntialDir = PromptGabaritInitialDir;
                }

                string path = PromptFileSelection(IntialDir);
                if (path != null)
                {
                    Settings.EmptyLayoutGabaritFile = path;
                    Settings.EmptyLayoutGabaritPresentationName = LayoutManager.Current.GetLayoutNamesFromFile(path).FirstOrDefault();
                }
            };
            settingsItem.Items.Add(chooseFile);

            // Sous-menu B : Choix de la présentation
            MenuItem layoutFormatItem = new MenuItem { Header = "Choix de la présentation" };
            BuildLayoutSubMenu(layoutFormatItem, currentViergeFile, (name) => Settings.EmptyLayoutGabaritPresentationName = name, Settings.EmptyLayoutGabaritPresentationName);
            settingsItem.Items.Add(layoutFormatItem);

            cm.Items.Add(settingsItem);
            cm.Items.Add(new Separator());

            // 2. Redéfinir le fichier de gabarit (Code existant conservé pour Settings.GabaritFile)
            MenuItem redefineItem = new MenuItem { Header = "Redéfinir le fichier de gabarit" };
            redefineItem.Click += (s, args) =>
            {
                var IntialDir = Settings.GabaritFile;
                if (string.IsNullOrEmpty(IntialDir) || !File.Exists(IntialDir))
                {
                    IntialDir = PromptGabaritInitialDir;
                }

                string path = PromptFileSelection(IntialDir);
                if (path != null)
                {
                    Settings.GabaritFile = path;
                }
            };
            cm.Items.Add(redefineItem);
            cm.PlacementTarget = btn;
            cm.Placement = PlacementMode.Bottom;
            cm.IsOpen = true;

            e.Handled = true;
        }

        private static void BuildLayoutSubMenu(MenuItem parent, string filePath, Action<string> onClick, string checkedName = null)
        {
            if (!string.IsNullOrEmpty(filePath))
            {
                var names = LayoutManager.Current.GetLayoutNamesFromFile(filePath);
                if (names.Count > 0)
                {
                    foreach (var name in names.OrderBy(n => n))
                    {
                        var item = new MenuItem { Header = name, IsChecked = name == checkedName };
                        item.Click += (s, e) => onClick(name);
                        parent.Items.Add(item);
                    }
                    return;
                }
            }
            parent.Items.Add(new MenuItem { Header = "(Aucun gabarit ou présentation)", IsEnabled = false });
        }

        private static string PromptFileSelection(string InitialDirectory)
        {
            var ofd = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Gabarits AutoCAD (*.dwt;*.dwg)|*.dwt;*.dwg|Tous les fichiers (*.*)|*.*",
                Title = "Sélectionner un fichier de gabarit",
                InitialDirectory = InitialDirectory
            };
            return (ofd.ShowDialog() == true) ? ofd.FileName : null;
        }

        private void Item_ToolTipOpening(object sender, ToolTipEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.ToolTip is ToolTip tt && fe.DataContext is LayoutTab tab)
            {
                if (fe.ContextMenu?.IsOpen == true || OverflowToggle.IsChecked == true)
                {
                    e.Handled = true;
                    return;
                }

                if ((tt.Content as Border)?.Child is System.Windows.Controls.Image img)
                {
                    img.Source = LayoutManager.Current.GetLayoutImage(tab.Title);
                }
            }
        }

        #endregion

        #region Menu Contextuel

        private void TabContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            if (sender is ContextMenu menu && menu.PlacementTarget is FrameworkElement fe && fe.DataContext is LayoutTab tab)
            {
                _dragStart = null; //avoid drag
                Debug.WriteLine("_dragStart to null");
                var targetTabs = GetTargetedTabsForContextMenu(sender);

                foreach (MenuItem menuItem in menu.Items.OfType<MenuItem>())
                {
                    switch (menuItem.Name)
                    {
                        case "TabMenuItem_Pin":
                            menuItem.Visibility = (!tab.IsPinned && !tab.IsModel) ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                            break;
                        case "TabMenuItem_Unpin":
                            menuItem.Visibility = (tab.IsPinned && !tab.IsModel) ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                            break;
                        case "TabMenuItem_Rename":
                        case "TabMenuItem_Delete":
                            menuItem.IsEnabled = !tab.IsModel;
                            break;
                        case "TabMenuItem_Publish":
                            menuItem.IsEnabled = targetTabs.Count > 1;
                            break;
                        case "TabMenuItem_CreateGp":
                            var ct = targetTabs.Count(t => t.IsInGroup);
                            menuItem.IsEnabled = !tab.IsModel && ct <= 0;
                            break;
                        case "TabMenuItem_CloseGp":
                            menuItem.Visibility = tab.IsInGroup ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                            break;
                        case "TabMenuItem_Duplicate":
                            PopulatePositionSubMenu(menuItem, ContextMenu_Duplicate_Click, tab, DuplicateOperation.Duplicate);
                            menuItem.IsEnabled = !tab.IsModel;
                            break;
                        case "TabMenuItem_Move":
                            PopulatePositionSubMenu(menuItem, ContextMenu_Move_Click, tab, DuplicateOperation.Move);
                            menuItem.IsEnabled = !tab.IsModel;
                            break;
                    }
                }
            }
        }

        private void ContextMenu_Epingler_Click(object sender, RoutedEventArgs e)
        {
            var targetTabs = GetTargetedTabsForContextMenu(sender, t => !t.IsPinned && !t.IsModel);
            if (targetTabs.Count == 0)
            {
                return;
            }

            using (Generic.GetLock())
            using (var tr = Generic.GetTrans())
            {
                foreach (var tab in targetTabs)
                {
                    tab.IsPinned = true;
                    if (!PinnedItems.Contains(tab))
                    {
                        PinnedItems.Add(tab);
                    }

                    if (GetLayoutFromTab(tr, tab, OpenMode.ForWrite) is Layout layout)
                    {
                        layout.SetLayoutUIState(tr, tab.ParentGroup?.Title, true, true); // (ou false pour Desepingler)
                    }
                }
                tr.Commit();
            }
            ClearSelection();
        }

        private void ContextMenu_Desepingler_Click(object sender, RoutedEventArgs e)
        {
            var targetTabs = GetTargetedTabsForContextMenu(sender, t => t.IsPinned && !t.IsModel);
            if (targetTabs.Count == 0)
            {
                return;
            }

            using (Generic.GetLock())
            using (var tr = Generic.GetTrans())
            {
                foreach (var tab in targetTabs)
                {
                    tab.IsPinned = false;
                    PinnedItems.Remove(tab);

                    if (GetLayoutFromTab(tr, tab, OpenMode.ForWrite) is Layout layout)
                    {
                        layout?.SetLayoutUIState(tr, tab.ParentGroup?.Title, true, false);
                    }
                }
                tr.Commit();
            }
            ClearSelection();
        }

        private void ContextMenu_Renommer_Click(object sender, RoutedEventArgs e)
        {
            var targetTabs = GetTargetedTabsForContextMenu(sender, t => !t.IsModel);
            if (targetTabs.Count == 0)
            {
                return;
            }

            var oldNames = targetTabs.ConvertAll(t => t.Title);
            var renameResults = ProcessRenamingUI(oldNames, "la présentation");
            if (renameResults.Count == 0)
            {
                return;
            }

            Editor ed = Generic.GetEditor();
            Database db = Generic.GetDatabase();

            using (Generic.GetLock())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                LayoutManager lm = LayoutManager.Current;

                foreach (var item in renameResults)
                {
                    try
                    {
                        lm.RenameLayout(item.Original, item.Renamed);
                        Generic.WriteMessage($"Renommé : {item.Original} -> {item.Renamed}");
                    }
                    catch (System.Exception ex)
                    {
                        Generic.WriteMessage($"Erreur lors du renommage de {item.Original} : {ex.Message}");
                    }
                }
                tr.Commit();
            }
            // Note: Pas besoin de rafraîchir manuellement les onglets ici si 
            // l'événement LayoutManager.Current.LayoutRenamed appel ReloadTabs().
        }

        public static string GetPlotFileName(LayoutTab targetTabs)
        {
            return FormatPlotFileName(targetTabs?.Title);
        }

        public static string GetPlotFileName(Layout layout)
        {
            return FormatPlotFileName(layout?.LayoutName);
        }

        public static string GetPlotFileName(List<LayoutTab> targetTabs)
        {
            return FormatPlotFileName(string.Join("+", targetTabs.FirstOrDefault()?.Title));
        }

        public static string GetPlotFileName(List<LayoutGroup> targetGroups)
        {
            return FormatPlotFileName(string.Join("+", targetGroups.Select(g => g.Title)));
        }

        public static string FormatPlotFileName(string LayoutName)
        {
            string fileNamePattern = Settings.PlotFileNamePattern;

            Document doc = Generic.GetDocument();
            Database db = Generic.GetDatabase();
            string docName = Path.GetFileNameWithoutExtension(doc.Name);

            string result = fileNamePattern
                .Replace("{%DocName%}", docName)
                .Replace("{%LayoutName%}", LayoutName);

            foreach (var keyValuePair in db.GetCustomProperties())
            {
                result = result.Replace($"{{%{keyValuePair.Key}%}}", keyValuePair.Value);
            }

            result = Regex.Replace(result, @"{%Date\.Format\(([^)]+)\)%}", match =>
            {
                string dateFormat = match.Groups[1].Value; //contient la valeur à l'intérieur des parenthèses (ex: "yyMMdd")
                return DateTime.Now.ToString(dateFormat);
            });

            return result
                .Replace('\\', '-')
                .Replace('/', '-')
                .RemoveInvalidFileNameChars();
        }

        public void Plot(List<LayoutTab> targetTabs, string FileName)
        {
            var recoverCurrentTab = _currentItem;
            var recoverSelectedTab = GetSelectedTabs();
            try
            {
                if (targetTabs.Count == 0)
                {
                    return;
                }

                Document doc = Generic.GetDocument();
                string docName = Path.GetFileNameWithoutExtension(doc.Name);
                string dwgDirectory = doc.GetPath();

                using (var tr = Generic.GetTrans())
                {
                    try
                    {
                        List<Layout> layoutListToPlot = new List<Layout>();
                        for (int i = 0; i < targetTabs.Count; i++)
                        {
                            if (GetLayoutFromTab(tr, targetTabs[i], OpenMode.ForRead) is Layout layout)
                            {
                                layoutListToPlot.Add(layout);
                            }
                        }

                        var plotsDevicesErrors = layoutListToPlot.IsPlotsDeviceAvailable();
                        if (plotsDevicesErrors.Count > 0)
                        {
                            foreach (var item in plotsDevicesErrors)
                            {
                                Generic.WriteMessage($"Le périphérique de traçage \"{item.Device}\" pour la présentation \"{item.LayoutName}\" n'est pas disponible.");
                            }
                            Generic.WriteMessage("Traçage annulé. Veuillez corriger les erreurs.");
                            return;
                        }

                        // SCÉNARIO 1 : Un seul fichier à tracer
                        if (layoutListToPlot.Count == 1)
                        {
                            SaveFileDialog saveFileDialog = new SaveFileDialog
                            {
                                Title = "Enregistrer la présentation",
                                Filter = "Fichier PDF (*.pdf)|*.pdf",
                                FileName = $"{FileName}",
                                InitialDirectory = dwgDirectory,
                                RestoreDirectory = false
                            };

                            if (saveFileDialog.ShowDialog() != true)
                            {
                                return; // Annulation utilisateur
                            }

                            bool retry;
                            do
                            {
                                var result = layoutListToPlot.PublishLayouts(saveFileDialog.FileName);
                                retry = false;

                                if (!result.Success && !result.IsCancelled)
                                {
                                    var dialogResult = System.Windows.Forms.MessageBox.Show(
                                        $"Erreur lors de l'impression : {result.Message}\n\nVoulez-vous réessayer ?",
                                        "Échec du traçage",
                                        System.Windows.Forms.MessageBoxButtons.YesNo,
                                        System.Windows.Forms.MessageBoxIcon.Warning);

                                    retry = (dialogResult == System.Windows.Forms.DialogResult.Yes);
                                }
                            } while (retry);
                        }
                        // SCÉNARIO 2 : Plusieurs fichiers à tracer
                        else
                        {
                            var folderDialog = new Autodesk.AutoCAD.Windows.OpenFileOrFolderDialog(
                                "Sélectionnez le dossier d'enregistrement", dwgDirectory, "pdf",
                                Generic.GetExtensionDLLName(),
                                OpenFileDialogFlags.AllowFoldersOnly |OpenFileDialogFlags.DefaultIsFolder | OpenFileDialogFlags.ForceDefaultFolder);
                            if (folderDialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                            {
                                return; // Annulation
                            }

                            string selectedFolder = folderDialog.FileOrFoldername;

                            // Liste de travail contenant les éléments restant à tracer
                            List<Layout> remainingLayouts = new List<Layout>(layoutListToPlot);
                            bool retry;

                            do
                            {
                                List<Layout> failedLayouts = new List<Layout>();

                                foreach (var tab in remainingLayouts)
                                {

                                    string fileName = Path.Combine(selectedFolder, $"{GetPlotFileName(tab)}.pdf");
                                    var result = tab.PublishLayouts(fileName);

                                    if (!result.Success)
                                    {
                                        failedLayouts.Add(tab);
                                        Generic.WriteMessage($"Erreur sur \"{tab.LayoutName}\" : {result.Message}");
                                    }
                                }

                                retry = false;

                                // S'il y a eu au moins un échec
                                if (failedLayouts.Count > 0)
                                {
                                    int totalCount = layoutListToPlot.Count;
                                    int errorCount = failedLayouts.Count;
                                    int successCount = totalCount - errorCount;

                                    var dialogResult = System.Windows.Forms.MessageBox.Show(
                                        $"{errorCount} erreur(s) sur {totalCount} présentation(s) ({successCount} réussie(s)).\n\nVoulez-vous retracer uniquement les {errorCount} présentation(s) en échec ?",
                                        "Échec partiel du traçage",
                                        System.Windows.Forms.MessageBoxButtons.YesNo,
                                        System.Windows.Forms.MessageBoxIcon.Warning);

                                    if (dialogResult == System.Windows.Forms.DialogResult.Yes)
                                    {
                                        remainingLayouts = failedLayouts; // On réessaye uniquement les échecs
                                        retry = true;
                                    }
                                }

                            } while (retry);
                        }

                        Generic.WriteMessage($"Traitement des présentations terminé.");
                    }
                    finally
                    {
                        tr.Commit();
                    }
                }
            }
            finally
            {
                SetCurrentItem(recoverCurrentTab);
                SetSelection(recoverSelectedTab);
            }
        }

        public void Publish(List<LayoutTab> targetTabs, string FileName)
        {
            var recoverCurrentTab = _currentItem;
            var recoverSelectedTab = GetSelectedTabs();
            targetTabs.ForEach(t => Debug.WriteLine(t.Title));
            try
            {
                if (targetTabs.Count == 0)
                {
                    return;
                }

                Document doc = Generic.GetDocument();
                string docPath = Path.GetFileNameWithoutExtension(doc.Name);
                string dwgDirectory = doc.GetPath();

                // UX : Demander l'emplacement et le nom du carnet PDF
                SaveFileDialog saveFileDialog = new SaveFileDialog
                {
                    Title = "Enregistrer la publication (Carnet)",
                    Filter = "Fichier PDF (*.pdf)|*.pdf",
                    FileName = $"{FileName}.pdf",
                    InitialDirectory = dwgDirectory,
                    RestoreDirectory = false,
                };

                if (saveFileDialog.ShowDialog() != true)
                {
                    return; // Si l'utilisateur annule, on arrête là.
                }

                string outputPath = saveFileDialog.FileName;

                using (var tr = Generic.GetTrans())
                {
                    var layouts = new List<Layout>();
                    foreach (var tab in targetTabs)
                    {
                        if (GetLayoutFromTab(tr, tab, OpenMode.ForRead) is Layout layout)
                        {
                            layouts.Add(layout);
                        }
                    }

                    if (layouts.Count > 0)
                    {
                        bool retry;
                        do
                        {
                            retry = false;
                            (bool Success, bool IsCancelled, string Message) result = layouts.PublishLayouts(outputPath);

                            if (!result.Success && !result.IsCancelled)
                            {
                                var dialogResult = System.Windows.Forms.MessageBox.Show(
                                    $"Une erreur est survenue lors de la publication du carnet PDF :\n\n{result.Message}\n\nVoulez-vous réessayer de publier les {layouts.Count} présentation(s) ?",
                                    "Échec de la publication",
                                    System.Windows.Forms.MessageBoxButtons.YesNo,
                                    System.Windows.Forms.MessageBoxIcon.Warning);

                                if (dialogResult == System.Windows.Forms.DialogResult.Yes)
                                {
                                    retry = true;
                                }
                                else
                                {
                                    Generic.WriteMessage("Publication annulée après échec.");
                                    return; // Sortie prématurée si refus de réessayer
                                }
                            }
                        } while (retry);
                    }

                    tr.Commit();
                }

                Generic.WriteMessage($"Publication de {targetTabs.Count} présentation(s) terminée.\n{outputPath}");
            }
            finally
            {
                SetCurrentItem(recoverCurrentTab);
                SetSelection(recoverSelectedTab);
            }
        }

        private void ContextMenu_Tracer_Click(object sender, RoutedEventArgs e)
        {
            var Layouts = GetTargetedTabsForContextMenu(sender, t => !t.IsModel);
            Plot(Layouts, GetPlotFileName(Layouts));
        }

        private void ContextMenu_Publier_Click(object sender, RoutedEventArgs e)
        {
            var Layouts = GetTargetedTabsForContextMenu(sender, t => !t.IsModel);
            Publish(Layouts, GetPlotFileName(Layouts));
        }

        private void ContextMenu_Supprimer_Click(object sender, RoutedEventArgs e)
        {
            var targetTabs = GetTargetedTabsForContextMenu(sender, t => !t.IsModel);
            if (targetTabs.Count == 0)
            {
                return;
            }

            using (Generic.GetLock())
            using (var tr = Generic.GetTrans())
            {
                foreach (var tab in targetTabs)
                {
                    try { LayoutManager.Current.DeleteLayout(tab.Title); } catch { }
                }
                tr.Commit();
            }
            ClearSelection();
        }

        private void ContextMenu_CreerGroupe_Click(object sender, RoutedEventArgs e)
        {
            var targetTabs = GetTargetedTabsForContextMenu(sender, t => !t.IsModel);
            if (targetTabs.Count == 0)
            {
                return;
            }




            var newGroup = new LayoutGroup { Title = GenerateUniqueGroupName("Nouveau Groupe"), IsExpanded = true };

            int insertIndex = Items.IndexOf(targetTabs.First());
            Items.Insert(insertIndex == -1 ? Items.Count : insertIndex, newGroup);

            foreach (var tab in targetTabs)
            {
                RemoveFromAll(tab, true, false);
                newGroup.Add(tab);
            }

            ClearSelection();
            SyncTabOrderToAutoCAD();

            RenameGroup(new List<LayoutGroup> { newGroup });
        }

        private void ContextMenu_RenommerGroupe_Click(object sender, RoutedEventArgs e)
        {
            var targetGroups = GetTargetedGroupsForContextMenu(sender);
            RenameGroup(targetGroups);
        }

        private void ContextMenu_TracerGroupe_Click(object sender, RoutedEventArgs e)
        {
            var targetTabs = new List<LayoutTab>();
            foreach (var targetGroup in GetTargetedGroupsForContextMenu(sender))
            {
                targetTabs.AddRange(targetGroup.SubTabs);
            }
            Plot(targetTabs, GetPlotFileName(GetTargetedGroupsForContextMenu(sender)));
        }

        private void ContextMenu_PublierGroupe_Click(object sender, RoutedEventArgs e)
        {
            var targetTabs = new List<LayoutTab>();
            var targetGroups = GetTargetedGroupsForContextMenu(sender);
            foreach (var targetGroup in targetGroups)
            {
                targetTabs.AddRange(targetGroup.SubTabs);
            }
            Publish(targetTabs, GetPlotFileName(targetGroups));
        }

        private void ContextMenu_SupprimerGroupeSeul_Click(object sender, RoutedEventArgs e)
        {
            var targetGroups = GetTargetedGroupsForContextMenu(sender);
            if (targetGroups == null || targetGroups.Count == 0)
            {
                return;
            }

            bool hasChanges = false;

            foreach (var targetGroup in targetGroups)
            {
                int groupIndex = Items.IndexOf(targetGroup);
                if (groupIndex == -1)
                {
                    continue; // Si le groupe n'est pas trouvé à la racine, on passe au suivant
                }
                foreach (var tab in targetGroup.SubTabs.ToList())
                {
                    targetGroup.Remove(tab);
                    Items.Insert(groupIndex++, tab);
                }

                // On supprime le groupe devenu vide
                Items.Remove(targetGroup);
                hasChanges = true;
            }

            if (hasChanges)
            {
                SyncTabOrderToAutoCAD();
                ClearSelection();
            }
        }
        private void ContextMenu_SupprimerGroupeEtContenu_Click(object sender, RoutedEventArgs e)
        {
            var targetGroups = GetTargetedGroupsForContextMenu(sender);
            if (targetGroups == null || targetGroups.Count == 0)
            {
                return;
            }

            bool hasChanges = false;

            using (Generic.GetLock())
            using (var tr = Generic.GetTrans())
            {
                foreach (var targetGroup in targetGroups)
                {
                    // Suppression des onglets dans AutoCAD
                    foreach (var tab in targetGroup.SubTabs.ToList())
                    {
                        try { LayoutManager.Current.DeleteLayout(tab.Title); } catch { }
                    }

                    // Suppression du groupe dans l'interface WPF
                    Items.Remove(targetGroup);
                    hasChanges = true;
                }

                tr.Commit();
            }

            if (hasChanges)
            {
                ClearSelection();
            }
        }

        private void SelectTabsInGroup_Click(object sender, RoutedEventArgs e)
        {
            var targetGroups = GetTargetedGroupsForContextMenu(sender);
            if (targetGroups == null || targetGroups.Count == 0)
            {
                return;
            }
            foreach (var targetGroup in targetGroups)
            {
                foreach (var tab in targetGroup.SubTabs)
                {
                    tab.IsSelected = true;
                }
            }
        }

        private void ContextMenu_FermerGroupe_Click(object sender, RoutedEventArgs e)
        {
            bool hasChanges = false;

            // 1. Essayer de récupérer le(s) groupe(s) ciblé(s) (si le clic vient de l'en-tête du groupe)
            var targetGroups = GetTargetedGroupsForContextMenu(sender);

            if (targetGroups != null && targetGroups.Count > 0)
            {
                foreach (var group in targetGroups)
                {
                    if (group.IsExpanded)
                    {
                        group.IsExpanded = false;
                        hasChanges = true;
                    }
                }
            }
            else
            {
                // 2. Sinon, récupérer les onglets ciblés et fermer leurs groupes parents (si le clic vient d'un onglet)
                var targetTabs = GetTargetedTabsForContextMenu(sender, t => t.IsInGroup);
                foreach (var tab in targetTabs)
                {
                    if (tab.ParentGroup != null && tab.ParentGroup.IsExpanded)
                    {
                        tab.ParentGroup.IsExpanded = false;
                        hasChanges = true;
                    }
                }
            }

            // Sauvegarde l'état d'expansion dans AutoCAD (pour qu'il reste fermé au redémarrage)
            if (hasChanges)
            {
                SyncTabOrderToAutoCAD();
            }
        }

        private void ContextMenu_Duplicate_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            if (!(menuItem?.Tag is Tuple<DuplicatePosition, LayoutItem> config))
            {
                return;
            }

            DuplicatePosition userChoicePosition = config.Item1;
            LayoutItem userChoiceTarget = config.Item2;

            var itemsToDuplicate = GetTargetedTabsAndGroupsForContextMenu(sender);

            if (itemsToDuplicate.Count == 0)
            {
                return;
            }

            IsSyncingFromWPF = true;

            try
            {
                using (Generic.GetLock())
                using (var tr = Generic.GetTrans())
                {
                    var newlyCreatedItems = new List<LayoutItem>();

                    // Déterminer si nous allons insérer à l'intérieur d'un groupe existant
                    LayoutGroup targetGroupForInsert = null;
                    if (userChoiceTarget is LayoutTab t && t.IsInGroup)
                    {
                        targetGroupForInsert = t.ParentGroup;
                    }
                    else if (userChoiceTarget is LayoutGroup lg &&
                            (userChoicePosition == DuplicatePosition.Beginning || userChoicePosition == DuplicatePosition.End))
                    {
                        targetGroupForInsert = lg;
                    }

                    // 3. Traitement de chaque élément
                    foreach (var item in itemsToDuplicate)
                    {
                        if (item is LayoutTab tab)
                        {
                            newlyCreatedItems.Add(DuplicateSingleTab(tr, tab));
                        }
                        else if (item is LayoutGroup group)
                        {
                            // Si on insère à l'intérieur d'un groupe, on extrait seulement les tabs
                            if (targetGroupForInsert != null)
                            {
                                foreach (var subTab in group.SubTabs)
                                {
                                    newlyCreatedItems.Add(DuplicateSingleTab(tr, subTab));
                                }
                            }
                            else
                            {
                                // Sinon, on duplique le groupe normalement (ex: Duplicate Before/After)
                                var newGroup = new LayoutGroup
                                {
                                    Title = GenerateUniqueGroupName(group.Title),
                                    IsExpanded = group.IsExpanded
                                };

                                foreach (var subTab in group.SubTabs)
                                {
                                    var newSubTab = DuplicateSingleTab(tr, subTab);
                                    newGroup.Add(newSubTab);
                                }

                                newlyCreatedItems.Add(newGroup);
                            }
                        }
                    }

                    InsertDuplicatedItems(newlyCreatedItems, userChoicePosition, userChoiceTarget);
                    tr.Commit();

                    SyncTabOrderToAutoCAD();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Erreur lors de la duplication : {ex.Message}");
            }
            finally
            {
                IsSyncingFromWPF = false;
                ReloadTabs(Generic.GetDocument());
            }
        }

        private void ContextMenu_Move_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;

            if (!(menuItem?.Tag is Tuple<DuplicatePosition, LayoutItem> config))
            {
                return;
            }

            DuplicatePosition userChoicePosition = config.Item1;
            LayoutItem userChoiceTarget = config.Item2;

            // 1. Déterminer ce qui doit être déplacé
            var itemsToMove = new List<LayoutItem>();
            var selectedItems = GetVisibleItemsList(false)
                .Where(i => i.IsSelected && !(i is LayoutTab tab && (tab.IsModel || tab.ParentGroup?.IsSelected == true)))
                .ToList();

            if (selectedItems.Count > 0)
            {
                itemsToMove.AddRange(selectedItems);
            }
            else
            {
                var targetGroups = GetTargetedGroupsForContextMenu(sender);
                if (targetGroups?.Count > 0)
                {
                    itemsToMove.AddRange(targetGroups);
                }
                else
                {
                    itemsToMove.AddRange(GetTargetedTabsForContextMenu(sender, t => !t.IsPinned && !t.IsModel));
                }
            }

            if (itemsToMove.Count == 0)
            {
                return;
            }

            // 2. Définir le groupe cible et l'index de base
            LayoutGroup targetGroupDest = null;
            if (userChoiceTarget is LayoutTab tabTarget && tabTarget.IsInGroup)
            {
                targetGroupDest = tabTarget.ParentGroup;
            }
            else if (userChoiceTarget is LayoutGroup groupTarget && (userChoicePosition == DuplicatePosition.Beginning || userChoicePosition == DuplicatePosition.End))
            {
                targetGroupDest = groupTarget;
            }

            int insertIndex = 0;
            switch (userChoicePosition)
            {
                case DuplicatePosition.Beginning:
                    insertIndex = 0;
                    break;
                case DuplicatePosition.End:
                    insertIndex = targetGroupDest != null ? targetGroupDest.SubTabs.Count : Items.Count;
                    break;
                case DuplicatePosition.Before:
                case DuplicatePosition.After:
                    int offset = userChoicePosition == DuplicatePosition.After ? 1 : 0;
                    if (targetGroupDest != null)
                    {
                        insertIndex = targetGroupDest.IndexOf(userChoiceTarget as LayoutTab) + offset;
                    }
                    else
                    {
                        insertIndex = userChoiceTarget != null ? Items.IndexOf(userChoiceTarget) + offset : Items.Count;
                    }

                    break;
            }

            // 3. Compensation des index (si on retire des éléments placés AVANT l'index cible)
            if (targetGroupDest != null)
            {
                insertIndex -= itemsToMove.Count(s => s is LayoutTab t && t.ParentGroup == targetGroupDest && targetGroupDest.IndexOf(t) < insertIndex);
            }
            else
            {
                insertIndex -= itemsToMove.Count(s => Items.Contains(s) && Items.IndexOf(s) < insertIndex);
            }

            insertIndex = Math.Max(0, insertIndex);

            // 4. Suppression et Réinsertion
            var itemsToProcess = itemsToMove.Where(i => !(i is LayoutTab t && itemsToMove.Contains(t.ParentGroup))).ToList();

            foreach (var item in itemsToProcess)
            {
                RemoveFromAll(item, true, false);
            }

            InsertItems(itemsToProcess, targetGroupDest, insertIndex);

            // 5. Nettoyage et synchronisation AutoCAD
            ClearSelection();
            SyncTabOrderToAutoCAD();
        }

        private void PopulatePositionSubMenu(MenuItem parentMenu, RoutedEventHandler clickHandler, LayoutTab sourceTab, DuplicateOperation duplicateOperation)
        {
            parentMenu.Items.Clear();

            if (((sourceTab?.IsInGroup == true) ? sourceTab.ParentGroup : null) is LayoutGroup defaultTarget)
            {
                // --- Boutons de base contextuels ---
                if (duplicateOperation == DuplicateOperation.Duplicate)
                {
                    var btnBefore = new MenuItem
                    {
                        Header = "Juste avant",
                        Tag = new Tuple<DuplicatePosition, LayoutItem>(DuplicatePosition.Before, sourceTab)
                    };
                    btnBefore.Click += clickHandler;
                    parentMenu.Items.Add(btnBefore);

                    var btnAfter = new MenuItem
                    {
                        Header = "Juste après",
                        Tag = new Tuple<DuplicatePosition, LayoutItem>(DuplicatePosition.After, sourceTab)
                    };
                    btnAfter.Click += clickHandler;
                    parentMenu.Items.Add(btnAfter);

                    parentMenu.Items.Add(new Separator());
                }

                var btnBeginning = new MenuItem
                {
                    Header = "Au début du groupe",
                    Tag = new Tuple<DuplicatePosition, LayoutItem>(DuplicatePosition.Beginning, defaultTarget)
                };
                btnBeginning.Click += clickHandler;
                parentMenu.Items.Add(btnBeginning);

                var btnEnd = new MenuItem
                {
                    Header = "À la fin du groupe",
                    Tag = new Tuple<DuplicatePosition, LayoutItem>(DuplicatePosition.End, defaultTarget)
                };
                btnEnd.Click += clickHandler;
                parentMenu.Items.Add(btnEnd);

                parentMenu.Items.Add(new Separator());

                var btnRootBeginning = new MenuItem { Header = "Au début de la liste (hors groupe)", Tag = new Tuple<DuplicatePosition, LayoutItem>(DuplicatePosition.Beginning, null) };
                btnRootBeginning.Click += clickHandler;
                parentMenu.Items.Add(btnRootBeginning);

                var btnRootEnd = new MenuItem { Header = "À la fin de la liste (hors groupe)", Tag = new Tuple<DuplicatePosition, LayoutItem>(DuplicatePosition.End, null) };
                btnRootEnd.Click += clickHandler;
                parentMenu.Items.Add(btnRootEnd);
            }
            else
            {
                // --- Boutons de base ---

                if (duplicateOperation == DuplicateOperation.Duplicate && sourceTab != null)
                {
                    var btnBefore = new MenuItem
                    {
                        Header = "Juste avant",
                        Tag = new Tuple<DuplicatePosition, LayoutItem>(DuplicatePosition.Before, sourceTab)
                    };
                    btnBefore.Click += clickHandler;
                    parentMenu.Items.Add(btnBefore);

                    var btnAfter = new MenuItem
                    {
                        Header = "Juste après",
                        Tag = new Tuple<DuplicatePosition, LayoutItem>(DuplicatePosition.After, sourceTab)
                    };
                    btnAfter.Click += clickHandler;
                    parentMenu.Items.Add(btnAfter);

                    parentMenu.Items.Add(new Separator());
                }

                var btnBeginning = new MenuItem { Header = "Au début", Tag = new Tuple<DuplicatePosition, LayoutItem>(DuplicatePosition.Beginning, null) };
                btnBeginning.Click += clickHandler;
                parentMenu.Items.Add(btnBeginning);

                var btnEnd = new MenuItem { Header = "À la fin", Tag = new Tuple<DuplicatePosition, LayoutItem>(DuplicatePosition.End, null) };
                btnEnd.Click += clickHandler;
                parentMenu.Items.Add(btnEnd);
            }


            parentMenu.Items.Add(new Separator());

            // --- Sous-menus dynamiques "Avant..." et "Après..." ---
            var menuBefore = new MenuItem { Header = "Avant..." };
            var menuAfter = new MenuItem { Header = "Après..." };

            foreach (var item in Items)
            {
                if (item is LayoutTab tab)
                {
                    menuBefore.Items.Add(CreatePositionMenuItem(tab, DuplicatePosition.Before, tab.Title, clickHandler));
                    menuAfter.Items.Add(CreatePositionMenuItem(tab, DuplicatePosition.After, tab.Title, clickHandler));
                }
                else if (item is LayoutGroup group)
                {
                    var groupMenuBefore = new MenuItem { Header = group.Title };
                    var groupMenuAfter = new MenuItem { Header = group.Title };

                    groupMenuBefore.Items.Add(CreatePositionMenuItem(group, DuplicatePosition.Before, "[Avant le groupe entier]", clickHandler));
                    groupMenuAfter.Items.Add(CreatePositionMenuItem(group, DuplicatePosition.After, "[Après le groupe entier]", clickHandler));
                    if (!Items.Any(t => t is LayoutGroup gp && gp.IsSelected))
                    {
                        if (group.SubTabs.Count > 0)
                        {
                            groupMenuBefore.Items.Add(new Separator());
                            groupMenuAfter.Items.Add(new Separator());
                        }

                        foreach (var subTab in group.SubTabs)
                        {
                            groupMenuBefore.Items.Add(CreatePositionMenuItem(subTab, DuplicatePosition.Before, subTab.Title, clickHandler));
                            groupMenuAfter.Items.Add(CreatePositionMenuItem(subTab, DuplicatePosition.After, subTab.Title, clickHandler));
                        }
                    }
                    else
                    {
                        groupMenuBefore.Items.Add(CreatePositionMenuItem(group, DuplicatePosition.Beginning, "[Au début dans le groupe]", clickHandler));
                        groupMenuAfter.Items.Add(CreatePositionMenuItem(group, DuplicatePosition.End, "[À la fin dans le groupe]", clickHandler));
                    }

                    menuBefore.Items.Add(groupMenuBefore);
                    menuAfter.Items.Add(groupMenuAfter);
                }
            }

            parentMenu.Items.Add(menuBefore);
            parentMenu.Items.Add(menuAfter);
        }

        private static MenuItem CreatePositionMenuItem(LayoutItem targetItem, DuplicatePosition position, string header, RoutedEventHandler clickHandler)
        {
            var menuItem = new MenuItem
            {
                Header = header,
                Tag = new Tuple<DuplicatePosition, LayoutItem>(position, targetItem)
            };
            menuItem.Click += clickHandler;
            return menuItem;
        }

        private static ContextMenu GetRootContextMenu(object sender)
        {
            // Si l'objet cliqué est DÉJÀ le ContextMenu (rare mais possible)
            if (sender is ContextMenu cm)
            {
                return cm;
            }

            FrameworkElement current = sender as FrameworkElement;

            // Remonte de Parent en Parent tant qu'on n'est pas tombé sur le ContextMenu racine
            while (current != null && !(current is ContextMenu))
            {
                current = current.Parent as FrameworkElement;
            }

            return current as ContextMenu;
        }
        private static LayoutItem GetRootLayoutItem(ContextMenu sender)
        {
            if (sender is null) { return null; }
            else if (sender.DataContext is LayoutItem lay)
            {
                return lay;
            }
            else if ((sender?.PlacementTarget as FrameworkElement)?.DataContext is LayoutItem lay2)
            {
                Debug.WriteLine("GetRootLayoutItem from PlacementTarget");
                return lay2;
            }
            return null;
        }

        private List<LayoutItem> GetTargetedTabsAndGroupsForContextMenu(object sender)
        {
            var Targeted = new HashSet<LayoutItem>();
            foreach (var tab in GetTargetedTabsForContextMenu(sender, t => !t.IsPinned && !t.IsModel))
            {
                if (tab.IsInGroup && tab.ParentGroup is LayoutGroup gp)
                {
                    if (gp.IsSelected)
                    {
                        Targeted.Add(gp);
                    }
                    else
                    {
                        Targeted.Add(tab);
                    }
                }
                else
                {
                    Targeted.Add(tab);
                }
            }
            return Targeted.ToList();
        }

        private List<LayoutGroup> GetTargetedGroupsForContextMenu(object sender)
        {
            if (sender is LayoutGroup senderLG)
            {
                return new List<LayoutGroup> { senderLG };
            }
            LayoutGroup clickedGroup = GetRootLayoutItem(GetRootContextMenu(sender)) as LayoutGroup;

            // Si le clic a été fait sur un groupe spécifique qui n'est pas sélectionné
            if (clickedGroup?.IsSelected == false)
            {
                return clickedGroup != null ? new List<LayoutGroup> { clickedGroup } : new List<LayoutGroup>();
            }

            // Sinon, on retourne la liste de tous les groupes sélectionnés à la racine
            return Items.OfType<LayoutGroup>().Where(g => g.IsSelected).Distinct().ToList();
        }

        private List<LayoutTab> GetTargetedTabsForContextMenu(object sender, Func<LayoutTab, bool> predicate = null)
        {
            predicate = predicate ?? (_ => true);
            LayoutTab clickedTab = GetRootLayoutItem(GetRootContextMenu(sender)) as LayoutTab;


            // Si le clic a été fait sur un onglet spécifique qui n'est ni sélectionné ni courant
            if (clickedTab?.IsSelected == false && clickedTab?.IsCurrent == false)
            {
                return predicate(clickedTab) ? new List<LayoutTab> { clickedTab } : new List<LayoutTab>();
            }

            // Sinon, on retourne la liste de tous les éléments sélectionnés/courants
            return GetVisibleItemsList()
                    .OfType<LayoutTab>()
                    .Where(t => (t.IsSelected || t.IsCurrent) && predicate(t)).Distinct()
                    .ToList();
        }


        #endregion

    }


    #region Modèles de Données (LayoutItems)

    public abstract class LayoutItem : INotifyPropertyChanged
    {
        private string _title;
        private bool _isPinned;
        private bool _isCurrent;
        private bool _isSelected;

        public string Title { get => _title; set { _title = value; OnPropertyChanged(); } }
        public bool IsPinned { get => _isPinned; set { _isPinned = value; OnPropertyChanged(); } }
        public bool IsCurrent { get => _isCurrent; set { _isCurrent = value; OnPropertyChanged(); } }
        public virtual bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged();
                }
            }
        }

        public object LayoutHandle { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class LayoutTab : LayoutItem
    {
        public static event Action SelectionChanged;

        private LayoutGroup _parentGroup;
        public LayoutGroup ParentGroup
        {
            get => _parentGroup;
            set { if (_parentGroup != value) { _parentGroup = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsInGroup)); } }
        }
        public bool IsInGroup => ParentGroup != null;
        public override bool IsSelected
        {
            get => base.IsSelected;
            set
            {
                if (base.IsSelected != value)
                {
                    base.IsSelected = value;
                    ParentGroup?.EvaluateGroupSelection();
                    SelectionChanged?.Invoke();
                }
            }
        }
        public bool IsModel { get; set; }
    }

    public class LayoutGroup : LayoutItem
    {
        private bool _isSyncing = false;
        private bool _isExpanded;

        public LayoutGroup()
        {
            SubTabs = new ReadOnlyObservableCollection<LayoutTab>(SubTabs_);
        }

        public override bool IsSelected
        {
            get => base.IsSelected;
            set
            {
                if (base.IsSelected != value)
                {
                    base.IsSelected = value;
                    if (!_isSyncing)
                    {
                        _isSyncing = true;
                        foreach (var tab in SubTabs_)
                        {
                            tab.IsSelected = value;
                        }

                        _isSyncing = false;
                    }
                }
            }
        }

        internal void EvaluateGroupSelection()
        {
            if (_isSyncing || SubTabs_.Count == 0)
            {
                return;
            }

            bool allSelected = SubTabs_.All(t => t.IsSelected);
            if (base.IsSelected != allSelected)
            {
                _isSyncing = true;
                base.IsSelected = allSelected;
                _isSyncing = false;
            }
        }

        public bool IsExpanded { get => _isExpanded; set { _isExpanded = value; OnPropertyChanged(); } }

        private ObservableCollection<LayoutTab> SubTabs_ { get; } = new ObservableCollection<LayoutTab>();
        public ReadOnlyObservableCollection<LayoutTab> SubTabs { get; }

        public void Add(LayoutTab tab) { tab.ParentGroup = this; SubTabs_.Add(tab); EvaluateGroupSelection(); }
        public void Insert(int index, LayoutTab tab) { tab.ParentGroup = this; SubTabs_.Insert(index, tab); EvaluateGroupSelection(); }
        public bool Remove(LayoutTab tab) { tab.ParentGroup = null; bool removed = SubTabs_.Remove(tab); if (removed) { EvaluateGroupSelection(); } return removed; }
        public bool Contains(LayoutTab tab) => SubTabs_.Contains(tab);
        public int IndexOf(LayoutTab tab) => SubTabs_.IndexOf(tab);
    }

    #endregion

    #region Extensions AutoCAD XData

    public static class XDataExtensions
    {
        public static (string GroupName, bool IsExpanded, bool IsPinned)? GetLayoutUIState(this Layout obj)
        {
            string appName = Generic.GetExtensionDLLName();
            ResultBuffer rb = obj.GetXDataForApplication(appName);

            if (rb != null)
            {
                string groupName = null;
                bool isExpanded = true;
                bool isPinned = false;
                int int16Index = 0;

                foreach (TypedValue tv in rb.AsArray())
                {
                    if (tv.TypeCode == (short)DxfCode.ExtendedDataAsciiString && tv.Value is string val && val.StartsWith("Group:"))
                    {
                        groupName = val.Substring(6);
                        if (string.IsNullOrEmpty(groupName))
                        {
                            groupName = null;
                        }
                    }
                    else if (tv.TypeCode == (short)DxfCode.ExtendedDataInteger16)
                    {
                        if (int16Index == 0)
                        {
                            isExpanded = (short)tv.Value == 1;
                        }
                        else if (int16Index == 1)
                        {
                            isPinned = (short)tv.Value == 1;
                        }

                        int16Index++;
                    }
                }
                return (groupName, isExpanded, isPinned);
            }
            return null;
        }

        public static void SetLayoutUIState(this Layout obj, Transaction tr, string groupName, bool isExpanded, bool isPinned)
        {
            string appName = Generic.GetExtensionDLLName();
            Database db = obj.Database;

            RegAppTable regTable = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (!regTable.Has(appName))
            {
                regTable.UpgradeOpen();
                RegAppTableRecord app = new RegAppTableRecord { Name = appName };
                regTable.Add(app);
                tr.AddNewlyCreatedDBObject(app, true);
            }

            obj.XData = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, appName),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "Group:" + (groupName ?? "")),
                new TypedValue((int)DxfCode.ExtendedDataInteger16, isExpanded ? (short)1 : (short)0),
                new TypedValue((int)DxfCode.ExtendedDataInteger16, isPinned ? (short)1 : (short)0)
            );
        }
    }

    #endregion

    public static class ScrollHelper
    {
        public static readonly DependencyProperty HorizontalOffsetProperty =
            DependencyProperty.RegisterAttached("HorizontalOffset", typeof(double), typeof(ScrollHelper),
                new PropertyMetadata(0.0, OnHorizontalOffsetChanged));

        public static void SetHorizontalOffset(DependencyObject target, double value)
            => target.SetValue(HorizontalOffsetProperty, value);

        private static void OnHorizontalOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ScrollViewer viewer)
            {
                viewer.ScrollToHorizontalOffset((double)e.NewValue);
            }
        }
    }
}