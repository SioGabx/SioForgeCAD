using SioForgeCAD.Commun.Extensions;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Control = System.Windows.Forms.Control;

namespace SioForgeCAD.Forms
{
    public partial class RenameDialog : Form
    {
        public class RenameItem : INotifyPropertyChanged
        {
            public event PropertyChangedEventHandler PropertyChanged;
            private void NotifyPropertyChanged([CallerMemberName] string propertyName = "")
                => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

            private bool include = true;
            private string original = string.Empty;
            private string renamed = string.Empty;

            public RenameItem(string original)
            {
                this.original = original;
                this.renamed = original;
            }

            public bool Include
            {
                get => include;
                set { include = value; NotifyPropertyChanged(); }
            }
            public string Original
            {
                get => original;
                set { original = value; NotifyPropertyChanged(); }
            }
            public string Renamed
            {
                get => renamed;
                set { renamed = value; NotifyPropertyChanged(); }
            }
        }
        private BindingSource _bindingSource;
        private readonly BindingList<RenameItem> _items = new BindingList<RenameItem>();
        private readonly Func<string, string, string> _transformationLogic;

        public RenameDialog(List<string> filesToRename, Func<string, string, string> transformationLogic)
        {
            InitializeComponent();
            InitializeHelperMenus();
            SetupDataGridView();
            // Initialisation des données
            foreach (var file in filesToRename)
            {
                _items.Add(new RenameItem(file));
            }
            _bindingSource = new BindingSource(_items, null);
            dataGridView1.DataSource = _bindingSource;

            // Liaison des événements de recherche (Assume que tu as ces noms de controls)
            txtSearch.TextChanged += (s, e) => ApplyRenameLogic();
            txtReplace.TextChanged += (s, e) => ApplyRenameLogic();
            chkUseRegex.CheckedChanged += (s, e) => ApplyRenameLogic();
            _transformationLogic = transformationLogic;
        }

        private void InitializeHelperMenus()
        {
            // --- 1. MENU REGEX (pour txtSearch) ---
            var regexPresets = new (string Label, string Token)[]
            {
        ("Tout le nom  (.+)", ".+"),
        ("Début du texte  (^)", "^"),
        ("Fin du texte  ($)", "$"),
        ("Capturer un groupe  (...)", "(.*)"),
        ("Uniquement des chiffres  (\\d+)", "\\d+"),
        ("Uniquement des lettres  ([a-zA-Z]+)", "[a-zA-Z]+"),
        ("Caractères alphanumériques  (\\w+)", "\\w+"),
        ("Espaces / séparateurs  ([\\s_-]+)", "[\\s_-]+"),
        ("Tout avant le dernier tiret/underscore  (.*)[_-]", "(.*)[_-]"),
        ("Tout après le dernier tiret/underscore  [_-](.*)$", "[_-](.*)$"),
        ("Numéro en fin de nom  (\\d+)$", "(\\d+)$"),
        ("Texte entre parenthèses  \\((.*?)\\)", "\\((.*?)\\)")
            };

            foreach (var item in regexPresets)
            {
                var menuItem = new ToolStripMenuItem(item.Label);
                menuItem.Click += (s, e) =>
                {
                    chkUseRegex.Checked = true;
                    InsertTextIntoTextBox(txtSearch, item.Token);
                };
                menuRegexHelper.Items.Add(menuItem);
            }

            // --- 2. MENU VARIABLES (pour txtReplace) ---
            var varPresets = new (string Label, string Token)[]
            {
        ("Groupe capturé 1  {$1}", "{$1}"),
        ("Groupe capturé 2  {$2}", "{$2}"),
        ("Texte recherché complet  {$0}", "{$0}"),
        ("Nom original complet  {orig}", "{orig}"),
        ("-", null), // Séparateur
        ("Numéro séquentiel  {index}", "{index}"),
        ("Numéro sur 3 chiffres  {index:000}", "{index:000}"),
        ("Numéro (lignes cochées)  {index_inc:00}", "{index_inc:00}"),
        ("Lettre séquentielle  {ALPHA}", "{ALPHA}"),
        ("Total d'éléments  {count}", "{count}"),
        ("-", null), // Séparateur
        ("Date du jour  {date}", "{date}"),
        ("Date compacte  {date:yyyyMMdd}", "{date:yyyyMMdd}"),
        ("Heure actuelle  {time}", "{time}"),
        ("Utilisateur Windows  {user}", "{user}"),
        ("Identifiant court  {guid}", "{guid}"),
        ("-", null), // Séparateur
        ("Groupe 1 en MAJUSCULES  {$1:upper}", "{$1:upper}"),
        ("Groupe 1 en minuscules  {$1:lower}", "{$1:lower}"),
        ("Original en MAJUSCULES  {orig:upper}", "{orig:upper}"),
        ("Original en minuscules  {orig:lower}", "{orig:lower}")
            };

            foreach (var item in varPresets)
            {
                if (item.Label == "-")
                {
                    menuVarHelper.Items.Add(new ToolStripSeparator());
                    continue;
                }

                var menuItem = new ToolStripMenuItem(item.Label);
                menuItem.Click += (s, e) =>
                {
                    InsertTextIntoTextBox(txtReplace, item.Token);
                };
                menuVarHelper.Items.Add(menuItem);
            }
        }

        public void UpdateMessage(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                lblMessage.Visible = false;
            }
            else
            {
                lblMessage.Text = text;
                lblMessage.Visible = true;
            }
        }

        public List<RenameItem> GetRenamingResults()
        {
            return _items.Where(x => x.Include && x.Original != x.Renamed).ToList();
        }

        private void SetupDataGridView()
        {
            dataGridView1.AutoGenerateColumns = false;
            dataGridView1.Columns.Clear();

            var includeCol = new DataGridViewCheckBoxColumn
            {
                HeaderText = "",
                DataPropertyName = nameof(RenameItem.Include),
                Name = nameof(RenameItem.Include),
                Width = 40,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None
            };

            var originalCol = new DataGridViewTextBoxColumn
            {
                HeaderText = "Original",
                DataPropertyName = nameof(RenameItem.Original),
                ReadOnly = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Gray }
            };

            var renamedCol = new DataGridViewTextBoxColumn
            {
                HeaderText = "Nouveau nom",
                DataPropertyName = nameof(RenameItem.Renamed),
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
            };

            dataGridView1.Columns.AddRange(includeCol, originalCol, renamedCol);

            // Setup Header Checkbox
            headerCheckBox.Size = new Size(15, 15);
            headerCheckBox.BackColor = Color.White;
            // On la place manuellement : X=13 pour l'aligner avec les autres checkbox, Y=10 pour centrer dans l'en-tête de 35px
            headerCheckBox.Location = new Point(13, 12);
            headerCheckBox.Checked = true;
            headerCheckBox.CheckedChanged += HeaderCheckBox_CheckedChanged;
            dataGridView1.Controls.Add(headerCheckBox);
            dataGridView1.CellValueChanged += DataGridView1_CellValueChanged;
            dataGridView1.CurrentCellDirtyStateChanged += DataGridView1_CurrentCellDirtyStateChanged;
            dataGridView1.CellFormatting += DataGridView1_CellFormatting;

        }

        /// <summary>
        /// Logique principale de renommage (Cœur de PowerRename)
        /// </summary>
        private void ApplyRenameLogic()
        {
            _bindingSource.RaiseListChangedEvents = false;
            try
            {
                string searchText = txtSearch.Text;
                string replaceText = txtReplace.Text;
                bool useRegex = chkUseRegex.Checked;

                int totalIndex = 1;
                int includedIndex = 1;
                int totalCount = _items.Count;

                foreach (var item in _items)
                {
                    // Si la case est décochée, on conserve le nom original et on passe au suivant
                    if (!item.Include)
                    {
                        item.Renamed = item.Original;
                        totalIndex++;
                        continue;
                    }

                    if (string.IsNullOrEmpty(searchText))
                    {
                        item.Renamed = item.Original;
                        totalIndex++;
                        includedIndex++;
                        continue;
                    }

                    try
                    {
                        string pattern = useRegex ? searchText : Regex.Escape(searchText);
                        RegexOptions options = useRegex ? RegexOptions.None : RegexOptions.IgnoreCase;

                        int currentTotalIdx = totalIndex;
                        int currentIncIdx = includedIndex;

                        string newItemName = Regex.Replace(item.Original, pattern, match =>
                        {
                            if (match.Length == 0 && match.Index == item.Original.Length && item.Original.Length > 0)
                            {
                                return string.Empty;
                            }

                            return ResolveVariables(replaceText, item, match, currentTotalIdx, currentIncIdx, totalCount);
                        }, options);

                        item.Renamed = _transformationLogic != null
                            ? _transformationLogic(item.Original, newItemName)
                            : newItemName;
                    }
                    catch
                    {
                        item.Renamed = item.Original;
                    }

                    totalIndex++;
                    includedIndex++; // Ici item.Include est forcément true
                }
            }
            finally
            {
                _bindingSource.RaiseListChangedEvents = true;
                _bindingSource.ResetBindings(false);
            }
        }

        private static string ResolveVariables(string template, RenameItem item, Match match, int index, int includedIndex, int totalCount)
        {
            if (string.IsNullOrEmpty(template)) return string.Empty;

            string result = template;

            // 1. Groupes Regex avec modificateur de casse optionnel : {$1}, {$1:upper}, {$2:lower}
            result = Regex.Replace(result, @"\{\$(\d+)(?::(upper|lower|title))?\}", m =>
            {
                if (int.TryParse(m.Groups[1].Value, out int groupIndex) && groupIndex >= 0 && groupIndex < match.Groups.Count)
                {
                    string val = match.Groups[groupIndex].Value;
                    return ApplyCaseModifier(val, m.Groups[2].Value);
                }
                return m.Value;
            }, RegexOptions.IgnoreCase);

            // 2. Nom original avec modificateur de casse : {orig}, {orig:upper}
            result = Regex.Replace(result, @"\{orig(?::(upper|lower|title))?\}", m =>
            {
                return ApplyCaseModifier(item.Original, m.Groups[1].Value);
            }, RegexOptions.IgnoreCase);

            // 3. Index global : {index} ou {index:000}
            result = Regex.Replace(result, @"\{index(?::([0#]+))?\}", m =>
            {
                string format = m.Groups[1].Success ? m.Groups[1].Value : "D";
                return index.ToString(format);
            }, RegexOptions.IgnoreCase);

            // 4. Index des éléments cochés uniquement : {index_inc} ou {index_inc:000}
            result = Regex.Replace(result, @"\{index_inc(?::([0#]+))?\}", m =>
            {
                string format = m.Groups[1].Success ? m.Groups[1].Value : "D";
                return includedIndex.ToString(format);
            }, RegexOptions.IgnoreCase);

            // 5. Index alphabétique : {alpha} (minuscule) ou {ALPHA} (majuscule)
            result = Regex.Replace(result, @"\{(alpha|ALPHA)\}", m =>
            {
                string alpha = ToExcelColumn(includedIndex);
                return m.Groups[1].Value == "ALPHA" ? alpha.ToUpperInvariant() : alpha.ToLowerInvariant();
            });

            // 6. Date et Heure avec format personnalisé optionnel : {date} ou {date:yyyyMMdd}
            result = Regex.Replace(result, @"\{date(?::([^}]+))?\}", m =>
            {
                string format = m.Groups[1].Success ? m.Groups[1].Value : "yyyy-MM-dd";
                try { return DateTime.Now.ToString(format); } catch { return m.Value; }
            }, RegexOptions.IgnoreCase);

            result = Regex.Replace(result, @"\{time(?::([^}]+))?\}", m =>
            {
                string format = m.Groups[1].Success ? m.Groups[1].Value : "HH-mm-ss";
                try { return DateTime.Now.ToString(format); } catch { return m.Value; }
            }, RegexOptions.IgnoreCase);

            // 7. Identifiant court unique : {guid} (4 caractères) ou {guid:8}
            result = Regex.Replace(result, @"\{guid(?::(\d+))?\}", m =>
            {
                int len = m.Groups[1].Success && int.TryParse(m.Groups[1].Value, out int parsed) ? Math.Min(parsed, 32) : 4;
                return Guid.NewGuid().ToString("N").Substring(0, len);
            }, RegexOptions.IgnoreCase);

            // 8. Variables statiques simples
            result = Regex.Replace(result, @"\{count\}", totalCount.ToString(), RegexOptions.IgnoreCase);
            result = Regex.Replace(result, @"\{user\}", Environment.UserName, RegexOptions.IgnoreCase);

            return result;
        }

        private static string ApplyCaseModifier(string input, string modifier)
        {
            if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(modifier)) return input;

            switch (modifier.ToLowerInvariant())
            {
                case "upper": return input.ToUpperInvariant();
                case "lower": return input.ToLowerInvariant();
                case "title": return System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(input.ToLower());
                default: return input;
            }
        }

        private static string ToExcelColumn(int index)
        {
            string column = string.Empty;
            while (index > 0)
            {
                int modulo = (index - 1) % 26;
                column = Convert.ToChar('A' + modulo) + column;
                index = (index - modulo) / 26;
            }
            return column;
        }
        private void DataGridView1_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex >= 0 && e.RowIndex < _items.Count)
            {
                var item = _items[e.RowIndex];

                if (!item.Include)
                {
                    e.CellStyle.ForeColor = Color.LightGray;
                    e.CellStyle.SelectionForeColor = Color.Gray; // Visible même si la ligne est sélectionnée
                }
                else
                {
                    // Colonne "Original" en gris, colonne "Nouveau nom" en noir
                    bool isOriginalCol = e.ColumnIndex == 1;
                    e.CellStyle.ForeColor = isOriginalCol ? Color.Gray : Color.Black;
                    e.CellStyle.SelectionForeColor = isOriginalCol ? Color.DimGray : Color.Black;
                }
            }
        }

        private bool _isUpdatingSelection = false;

        #region Events Grid

        private void HeaderCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            if (_isUpdatingSelection) return;
            _isUpdatingSelection = true;

            try
            {
                _bindingSource.RaiseListChangedEvents = false;
                foreach (var item in _items)
                {
                    item.Include = headerCheckBox.Checked;
                }
                _bindingSource.RaiseListChangedEvents = true;
            }
            finally
            {
                _isUpdatingSelection = false;
            }

            ApplyRenameLogic(); // Recalcule et rafraîchit la grille
        }

        private void DataGridView1_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_isUpdatingSelection) return;

            if (e.RowIndex >= 0 && dataGridView1.Columns[e.ColumnIndex].Name == nameof(RenameItem.Include))
            {
                _isUpdatingSelection = true;
                try
                {
                    _bindingSource.RaiseListChangedEvents = false;
                    bool newValue = _items[e.RowIndex].Include;

                    foreach (DataGridViewRow row in dataGridView1.SelectedRows)
                    {
                        if (row.DataBoundItem is RenameItem item)
                        {
                            item.Include = newValue;
                        }
                    }

                    if (Control.ModifierKeys.HasFlag(Keys.Control) || Control.ModifierKeys.HasFlag(Keys.Shift))
                    {
                        dataGridView1.Rows[e.RowIndex].Selected = true;
                    }
                    _bindingSource.RaiseListChangedEvents = true;
                }
                finally
                {
                    _isUpdatingSelection = false;
                }

                UpdateHeaderCheckBoxState();
                ApplyRenameLogic(); // Recalcule immédiatement les noms et index
            }
        }

        private void DataGridView1_CurrentCellDirtyStateChanged(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentCell is DataGridViewCheckBoxCell)
            {
                dataGridView1.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        }

        private void UpdateHeaderCheckBoxState()
        {
            headerCheckBox.CheckedChanged -= HeaderCheckBox_CheckedChanged;
            headerCheckBox.Checked = _items.Count > 0 && _items.All(x => x.Include);
            headerCheckBox.CheckedChanged += HeaderCheckBox_CheckedChanged;
        }

      
        #endregion

        // Bouton Valider final
        private void BtnApply_Click(object sender, EventArgs e)
        {
            var results = _items.Where(x => x.Include && x.Original != x.Renamed).ToList();
            this.DialogResult = DialogResult.OK;
        }
        private void RenameDialog_Shown(object sender, EventArgs e)
        {
            txtSearch.Focus();
        }

        #region Context Menu Events

        private void CopyOriginalMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.SelectedRows.Count > 0)
            {
                List<string> SelectedRowsOriginal = new List<string>();
                foreach (DataGridViewRow row in dataGridView1.SelectedRows)
                {
                    if (row.DataBoundItem is RenameItem item)
                    {
                        SelectedRowsOriginal.Add(item.Original);
                    }
                }
                Clipboard.SetText(string.Join(",\n", SelectedRowsOriginal));
            }
        }

        private void CopyRenamedMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.SelectedRows.Count > 0)
            {
                List<string> SelectedRowsRenamed = new List<string>();
                foreach (DataGridViewRow row in dataGridView1.SelectedRows)
                {
                    if (row.DataBoundItem is RenameItem item)
                    {
                        SelectedRowsRenamed.Add(item.Renamed);
                    }
                }
                Clipboard.SetText(string.Join(",\n", SelectedRowsRenamed));
            }
        }

        private void SetSelectedItemsIncludeState(bool includeState)
        {
            if (dataGridView1.SelectedRows.Count == 0) return;

            _isUpdatingSelection = true;
            try
            {
                _bindingSource.RaiseListChangedEvents = false;
                foreach (DataGridViewRow row in dataGridView1.SelectedRows)
                {
                    if (row.DataBoundItem is RenameItem item)
                    {
                        item.Include = includeState;
                    }
                }
                _bindingSource.RaiseListChangedEvents = true;
            }
            finally
            {
                _isUpdatingSelection = false;
            }

            UpdateHeaderCheckBoxState();
            ApplyRenameLogic();
        }

        private void SelectToolStripMenuItem_Click(object sender, EventArgs e)
            => SetSelectedItemsIncludeState(true);

        private void DeselectToolStripMenuItem_Click(object sender, EventArgs e)
            => SetSelectedItemsIncludeState(false);

        #endregion
        private static void InsertTextIntoTextBox(TextBox textBox, string textToInsert)
        {
            int selectionStart = textBox.SelectionStart;
            textBox.Text = textBox.Text.Remove(selectionStart, textBox.SelectionLength)
                                       .Insert(selectionStart, textToInsert);
            textBox.SelectionStart = selectionStart + textToInsert.Length;
            textBox.SelectionLength = 0;
            textBox.Focus();
        }

        private void BtnRegexHelper_Click(object sender, EventArgs e)
        {
            menuRegexHelper.Show(btnRegexHelper, new Point(0, btnRegexHelper.Height));
        }

        private void BtnVarHelper_Click(object sender, EventArgs e)
        {
            menuVarHelper.Show(btnVarHelper, new Point(0, btnVarHelper.Height));
        }
    }
}