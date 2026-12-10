using SioForgeCAD.Commun;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace SioForgeCAD.Forms
{
    public partial class InputDialogBox : Form
    {
        public InputDialogBox(IEnumerable<string> suggestions = null)
        {
            InitializeComponent();
            this.Text = Generic.GetExtensionDLLName();

            ConfigureAutoComplete((!(suggestions is null) || !suggestions.Any()), suggestions);
        }

        public void ConfigureAutoComplete(bool enable, IEnumerable<string> suggestions = null)
        {
            if (enable)
            {
                UserInputBox.AutoCompleteMode = AutoCompleteMode.SuggestAppend; // Ou Suggest
                UserInputBox.AutoCompleteSource = AutoCompleteSource.CustomSource;

                if (suggestions != null)
                {
                    var source = new AutoCompleteStringCollection();
                    source.AddRange(suggestions.ToArray());
                    UserInputBox.AutoCompleteCustomSource = source;
                }
            }
            else
            {
                UserInputBox.AutoCompleteMode = AutoCompleteMode.None;
                UserInputBox.AutoCompleteSource = AutoCompleteSource.None;
            }
        }

        public string GetUserInput()
        {
            return UserInputBox.Text;
        }

        public void SetUserInputPlaceholder(string UserInputBoxPlaceholder)
        {
            UserInputBox.Text = UserInputBoxPlaceholder;
        }

        public void SetPrompt(string Prompt)
        {
            PromptLabel.Text = Prompt;
        }

        public void SetCursorAtEnd()
        {
            UserInputBox.Focus();
            UserInputBox.SelectionStart = UserInputBox.TextLength;
            UserInputBox.ScrollToCaret();
        }

        public void SelectAll()
        {
            UserInputBox.Focus();
            UserInputBox.SelectAll();
        }

        private void PromptAcceptButton_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.OK;
        }

        private void PromptCancelButton_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.Cancel;
        }

        private void UserInputBox_Validated(object sender, EventArgs e)
        {
        }
    }
}