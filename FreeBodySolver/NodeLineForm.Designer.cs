namespace FreeBodySolver
{
	partial class NodeLineForm : System.Windows.Forms.Form
	{
		private System.ComponentModel.IContainer components = null;

		protected override void Dispose(bool disposing)
		{
			if (disposing && (components != null))
			{
				components.Dispose();
			}
			base.Dispose(disposing);
		}

		#region Windows Form Designer generated code

		private void InitializeComponent()
		{
            this.topPanel = new System.Windows.Forms.Panel();
            this.definitions = new System.Windows.Forms.GroupBox();
            this.btnClear = new System.Windows.Forms.Button();
            this.cmbSectionDb = new System.Windows.Forms.ComboBox();
            this.label1 = new System.Windows.Forms.Label();
            this.btnDimH = new System.Windows.Forms.Button();
            this.btnDimV = new System.Windows.Forms.Button();
            this.btnDimA = new System.Windows.Forms.Button();
            this.btnDeflAdd = new System.Windows.Forms.Button();
            this.groupBox2 = new System.Windows.Forms.GroupBox();
            this.lblNodeId = new System.Windows.Forms.Label();
            this.btnDeleteLine = new System.Windows.Forms.Button();
            this.btnDeleteNode = new System.Windows.Forms.Button();
            this.txtNodeId = new System.Windows.Forms.TextBox();
            this.btnDeleteSupport = new System.Windows.Forms.Button();
            this.lblNodeX = new System.Windows.Forms.Label();
            this.btnAddSupport = new System.Windows.Forms.Button();
            this.txtNodeX = new System.Windows.Forms.TextBox();
            this.lblNodeY = new System.Windows.Forms.Label();
            this.btnAddLineBySelect = new System.Windows.Forms.Button();
            this.txtNodeY = new System.Windows.Forms.TextBox();
            this.btnAddLine = new System.Windows.Forms.Button();
            this.btnAddNode = new System.Windows.Forms.Button();
            this.btnAddNodeOnLine = new System.Windows.Forms.Button();
            this.txtLineB = new System.Windows.Forms.TextBox();
            this.lblLineB = new System.Windows.Forms.Label();
            this.lblLineA = new System.Windows.Forms.Label();
            this.txtLineA = new System.Windows.Forms.TextBox();
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.chkShowLineIds = new System.Windows.Forms.CheckBox();
            this.chkShowDimensions = new System.Windows.Forms.CheckBox();
            this.chkShowMinMax = new System.Windows.Forms.CheckBox();
            this.chkShowNodeIds = new System.Windows.Forms.CheckBox();
            this.chkShowSectionInfo = new System.Windows.Forms.CheckBox();
            this.chkShowBuckling = new System.Windows.Forms.CheckBox();
            this.chkShowUniformLoads = new System.Windows.Forms.CheckBox();
            this.chkShowNodalLoads = new System.Windows.Forms.CheckBox();
            this.chkShowDeflGroups = new System.Windows.Forms.CheckBox();
            this.btnAssignMaterial = new System.Windows.Forms.Button();
            this.btnSection = new System.Windows.Forms.Button();
            this.btnAddLoad = new System.Windows.Forms.Button();
            this.btnAddLoadLine = new System.Windows.Forms.Button();
            this.btnZoomExtent = new System.Windows.Forms.Button();
            this.btnSolve = new System.Windows.Forms.Button();
            this.lblUnit = new System.Windows.Forms.Label();
            this.cmbUnitSystem = new System.Windows.Forms.ComboBox();
            this.btnNewModel = new System.Windows.Forms.Button();
            this.btnLoadModel = new System.Windows.Forms.Button();
            this.btnImportDxf = new System.Windows.Forms.Button();
            this.btnSaveModel = new System.Windows.Forms.Button();
            this.btnSaveAsModel = new System.Windows.Forms.Button();
            this.btnUndo = new System.Windows.Forms.Button();
            this.btnRedo = new System.Windows.Forms.Button();
            this.btnModal = new System.Windows.Forms.Button();
            this.btnConnections = new System.Windows.Forms.Button();
            this.btnDesignCheck = new System.Windows.Forms.Button();
            this.canvas = new System.Windows.Forms.PictureBox();
            this.statusLabel = new System.Windows.Forms.Label();
            this.lstNodes = new System.Windows.Forms.ListBox();
            this.lstLines = new System.Windows.Forms.ListBox();
            this.mainMenu = new System.Windows.Forms.MenuStrip();
            this.miFile = new System.Windows.Forms.ToolStripMenuItem();
            this.miNew = new System.Windows.Forms.ToolStripMenuItem();
            this.miOpen = new System.Windows.Forms.ToolStripMenuItem();
            this.sep1 = new System.Windows.Forms.ToolStripSeparator();
            this.miSave = new System.Windows.Forms.ToolStripMenuItem();
            this.miSaveAs = new System.Windows.Forms.ToolStripMenuItem();
            this.sep2 = new System.Windows.Forms.ToolStripSeparator();
            this.miImportDxf = new System.Windows.Forms.ToolStripMenuItem();
            this.sep3 = new System.Windows.Forms.ToolStripSeparator();
            this.miExit = new System.Windows.Forms.ToolStripMenuItem();
            this.miEdit = new System.Windows.Forms.ToolStripMenuItem();
            this.miUndo = new System.Windows.Forms.ToolStripMenuItem();
            this.miRedo = new System.Windows.Forms.ToolStripMenuItem();
            this.sep4 = new System.Windows.Forms.ToolStripSeparator();
            this.miClearSelection = new System.Windows.Forms.ToolStripMenuItem();
            this.miGeometry = new System.Windows.Forms.ToolStripMenuItem();
            this.miGeoNode = new System.Windows.Forms.ToolStripMenuItem();
            this.miGeoLine = new System.Windows.Forms.ToolStripMenuItem();
            this.miGeoSupport = new System.Windows.Forms.ToolStripMenuItem();
            this.miView = new System.Windows.Forms.ToolStripMenuItem();
            this.miZoomExtent = new System.Windows.Forms.ToolStripMenuItem();
            this.sep5 = new System.Windows.Forms.ToolStripSeparator();
            this.miShowSectionInfo = new System.Windows.Forms.ToolStripMenuItem();
            this.miShowLineIds = new System.Windows.Forms.ToolStripMenuItem();
            this.miShowNodeIds = new System.Windows.Forms.ToolStripMenuItem();
            this.miShowMinMax = new System.Windows.Forms.ToolStripMenuItem();
            this.miShowDimensions = new System.Windows.Forms.ToolStripMenuItem();
            this.sep6 = new System.Windows.Forms.ToolStripSeparator();
            this.miShowUniformLoads = new System.Windows.Forms.ToolStripMenuItem();
            this.miShowNodalLoads = new System.Windows.Forms.ToolStripMenuItem();
            this.miShowDeflGroups = new System.Windows.Forms.ToolStripMenuItem();
            this.miShowBuckling = new System.Windows.Forms.ToolStripMenuItem();
            this.miSettings = new System.Windows.Forms.ToolStripMenuItem();
            this.miUnits = new System.Windows.Forms.ToolStripMenuItem();
            this.miMetric = new System.Windows.Forms.ToolStripMenuItem();
            this.miImperial = new System.Windows.Forms.ToolStripMenuItem();
            this.sep7 = new System.Windows.Forms.ToolStripSeparator();
            this.miCode = new System.Windows.Forms.ToolStripMenuItem();
            this.miLoadCode = new System.Windows.Forms.ToolStripMenuItem();
            this.miDesignCode = new System.Windows.Forms.ToolStripMenuItem();
            this.miSections = new System.Windows.Forms.ToolStripMenuItem();
            this.miMaterials = new System.Windows.Forms.ToolStripMenuItem();
            this.miLoads = new System.Windows.Forms.ToolStripMenuItem();
            this.miNodeLoad = new System.Windows.Forms.ToolStripMenuItem();
            this.miLineLoad = new System.Windows.Forms.ToolStripMenuItem();
            this.miAnalysis = new System.Windows.Forms.ToolStripMenuItem();
            this.miStatic = new System.Windows.Forms.ToolStripMenuItem();
            this.miModal = new System.Windows.Forms.ToolStripMenuItem();
            this.miDesign = new System.Windows.Forms.ToolStripMenuItem();
            this.miDesignCheck = new System.Windows.Forms.ToolStripMenuItem();
            this.miConnections = new System.Windows.Forms.ToolStripMenuItem();
            this.miExport = new System.Windows.Forms.ToolStripMenuItem();
            this.miExportImage = new System.Windows.Forms.ToolStripMenuItem();
            this.miExportReport = new System.Windows.Forms.ToolStripMenuItem();
            this.topPanel.SuspendLayout();
            this.definitions.SuspendLayout();
            this.groupBox2.SuspendLayout();
            this.groupBox1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.canvas)).BeginInit();
            this.mainMenu.SuspendLayout();
            this.SuspendLayout();
            // 
            // topPanel
            // 
            this.topPanel.Controls.Add(this.definitions);
            this.topPanel.Controls.Add(this.groupBox2);
            this.topPanel.Controls.Add(this.groupBox1);
            this.topPanel.Dock = System.Windows.Forms.DockStyle.Top;
            this.topPanel.Location = new System.Drawing.Point(0, 24);
            this.topPanel.Name = "topPanel";
            this.topPanel.Size = new System.Drawing.Size(1375, 110);
            this.topPanel.TabIndex = 4;
            this.topPanel.Paint += new System.Windows.Forms.PaintEventHandler(this.topPanel_Paint);
            // 
            // definitions
            // 
            this.definitions.Controls.Add(this.btnClear);
            this.definitions.Controls.Add(this.cmbSectionDb);
            this.definitions.Controls.Add(this.label1);
            this.definitions.Controls.Add(this.btnDimH);
            this.definitions.Controls.Add(this.btnDimV);
            this.definitions.Controls.Add(this.btnDimA);
            this.definitions.Controls.Add(this.btnDeflAdd);
            this.definitions.Location = new System.Drawing.Point(469, 6);
            this.definitions.Name = "definitions";
            this.definitions.Size = new System.Drawing.Size(362, 95);
            this.definitions.TabIndex = 43;
            this.definitions.TabStop = false;
            this.definitions.Text = "Definitions";
            // 
            // btnClear
            // 
            this.btnClear.Location = new System.Drawing.Point(238, 32);
            this.btnClear.Name = "btnClear";
            this.btnClear.Size = new System.Drawing.Size(110, 25);
            this.btnClear.TabIndex = 25;
            this.btnClear.Text = "Seçimi Temizle";
            this.btnClear.UseVisualStyleBackColor = true;
            this.btnClear.Click += new System.EventHandler(this.BtnClear_Click);
            // 
            // cmbSectionDb
            // 
            this.cmbSectionDb.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbSectionDb.FormattingEnabled = true;
            this.cmbSectionDb.Location = new System.Drawing.Point(122, 34);
            this.cmbSectionDb.Name = "cmbSectionDb";
            this.cmbSectionDb.Size = new System.Drawing.Size(110, 21);
            this.cmbSectionDb.TabIndex = 20;
            this.cmbSectionDb.DropDown += new System.EventHandler(this.CmbSectionDb_DropDown);
            this.cmbSectionDb.SelectionChangeCommitted += new System.EventHandler(this.CmbSectionDb_SelectionChangeCommitted);
            this.cmbSectionDb.Format += new System.Windows.Forms.ListControlConvertEventHandler(this.CmbSectionDb_Format);
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(122, 17);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(92, 13);
            this.label1.TabIndex = 40;
            this.label1.Text = "Section Database";
            // 
            // btnDimH
            // 
            this.btnDimH.Location = new System.Drawing.Point(6, 62);
            this.btnDimH.Name = "btnDimH";
            this.btnDimH.Size = new System.Drawing.Size(110, 25);
            this.btnDimH.TabIndex = 51;
            this.btnDimH.Text = "Horizontal Dim";
            this.btnDimH.UseVisualStyleBackColor = true;
            this.btnDimH.Click += new System.EventHandler(this.BtnDimH_Click);
            // 
            // btnDimV
            // 
            this.btnDimV.Location = new System.Drawing.Point(122, 62);
            this.btnDimV.Name = "btnDimV";
            this.btnDimV.Size = new System.Drawing.Size(110, 25);
            this.btnDimV.TabIndex = 52;
            this.btnDimV.Text = "Vertical Dim";
            this.btnDimV.UseVisualStyleBackColor = true;
            this.btnDimV.Click += new System.EventHandler(this.BtnDimV_Click);
            // 
            // btnDimA
            // 
            this.btnDimA.Location = new System.Drawing.Point(238, 62);
            this.btnDimA.Name = "btnDimA";
            this.btnDimA.Size = new System.Drawing.Size(110, 25);
            this.btnDimA.TabIndex = 53;
            this.btnDimA.Text = "Aligned Dim";
            this.btnDimA.UseVisualStyleBackColor = true;
            this.btnDimA.Click += new System.EventHandler(this.BtnDimA_Click);
            // 
            // btnDeflAdd
            // 
            this.btnDeflAdd.Location = new System.Drawing.Point(6, 31);
            this.btnDeflAdd.Name = "btnDeflAdd";
            this.btnDeflAdd.Size = new System.Drawing.Size(110, 25);
            this.btnDeflAdd.TabIndex = 55;
            this.btnDeflAdd.Text = "Deflection Group";
            this.btnDeflAdd.UseVisualStyleBackColor = true;
            this.btnDeflAdd.Click += new System.EventHandler(this.BtnDeflAdd_Click);
            // 
            // groupBox2
            // 
            this.groupBox2.Controls.Add(this.lblNodeId);
            this.groupBox2.Controls.Add(this.btnDeleteLine);
            this.groupBox2.Controls.Add(this.btnDeleteNode);
            this.groupBox2.Controls.Add(this.txtNodeId);
            this.groupBox2.Controls.Add(this.btnDeleteSupport);
            this.groupBox2.Controls.Add(this.lblNodeX);
            this.groupBox2.Controls.Add(this.btnAddSupport);
            this.groupBox2.Controls.Add(this.txtNodeX);
            this.groupBox2.Controls.Add(this.lblNodeY);
            this.groupBox2.Controls.Add(this.btnAddLineBySelect);
            this.groupBox2.Controls.Add(this.txtNodeY);
            this.groupBox2.Controls.Add(this.btnAddLine);
            this.groupBox2.Controls.Add(this.btnAddNode);
            this.groupBox2.Controls.Add(this.btnAddNodeOnLine);
            this.groupBox2.Controls.Add(this.txtLineB);
            this.groupBox2.Controls.Add(this.lblLineB);
            this.groupBox2.Controls.Add(this.lblLineA);
            this.groupBox2.Controls.Add(this.txtLineA);
            this.groupBox2.Location = new System.Drawing.Point(12, 6);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new System.Drawing.Size(451, 146);
            this.groupBox2.TabIndex = 42;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "Geometry";
            // 
            // lblNodeId
            // 
            this.lblNodeId.AutoSize = true;
            this.lblNodeId.Location = new System.Drawing.Point(7, 22);
            this.lblNodeId.Name = "lblNodeId";
            this.lblNodeId.Size = new System.Drawing.Size(50, 13);
            this.lblNodeId.TabIndex = 0;
            this.lblNodeId.Text = "Node ID:";
            // 
            // btnDeleteLine
            // 
            this.btnDeleteLine.Location = new System.Drawing.Point(232, 109);
            this.btnDeleteLine.Name = "btnDeleteLine";
            this.btnDeleteLine.Size = new System.Drawing.Size(90, 25);
            this.btnDeleteLine.TabIndex = 24;
            this.btnDeleteLine.Text = "Delete Line";
            this.btnDeleteLine.UseVisualStyleBackColor = true;
            this.btnDeleteLine.Click += new System.EventHandler(this.BtnDeleteLine_Click);
            // 
            // btnDeleteNode
            // 
            this.btnDeleteNode.Location = new System.Drawing.Point(232, 45);
            this.btnDeleteNode.Name = "btnDeleteNode";
            this.btnDeleteNode.Size = new System.Drawing.Size(90, 25);
            this.btnDeleteNode.TabIndex = 23;
            this.btnDeleteNode.Text = "Delete Node";
            this.btnDeleteNode.UseVisualStyleBackColor = true;
            this.btnDeleteNode.Click += new System.EventHandler(this.BtnDeleteNode_Click);
            // 
            // txtNodeId
            // 
            this.txtNodeId.Location = new System.Drawing.Point(63, 19);
            this.txtNodeId.Name = "txtNodeId";
            this.txtNodeId.Size = new System.Drawing.Size(60, 20);
            this.txtNodeId.TabIndex = 1;
            // 
            // btnDeleteSupport
            // 
            this.btnDeleteSupport.Location = new System.Drawing.Point(350, 45);
            this.btnDeleteSupport.Name = "btnDeleteSupport";
            this.btnDeleteSupport.Size = new System.Drawing.Size(90, 25);
            this.btnDeleteSupport.TabIndex = 22;
            this.btnDeleteSupport.Text = "Delete Support";
            this.btnDeleteSupport.UseVisualStyleBackColor = true;
            this.btnDeleteSupport.Click += new System.EventHandler(this.BtnDeleteSupport_Click);
            // 
            // lblNodeX
            // 
            this.lblNodeX.AutoSize = true;
            this.lblNodeX.Location = new System.Drawing.Point(133, 22);
            this.lblNodeX.Name = "lblNodeX";
            this.lblNodeX.Size = new System.Drawing.Size(17, 13);
            this.lblNodeX.TabIndex = 2;
            this.lblNodeX.Text = "X:";
            // 
            // btnAddSupport
            // 
            this.btnAddSupport.Location = new System.Drawing.Point(350, 14);
            this.btnAddSupport.Name = "btnAddSupport";
            this.btnAddSupport.Size = new System.Drawing.Size(90, 25);
            this.btnAddSupport.TabIndex = 21;
            this.btnAddSupport.Text = "Add Support";
            this.btnAddSupport.UseVisualStyleBackColor = true;
            this.btnAddSupport.Click += new System.EventHandler(this.BtnAddSupport_Click);
            // 
            // txtNodeX
            // 
            this.txtNodeX.Location = new System.Drawing.Point(154, 19);
            this.txtNodeX.Name = "txtNodeX";
            this.txtNodeX.Size = new System.Drawing.Size(60, 20);
            this.txtNodeX.TabIndex = 3;
            // 
            // lblNodeY
            // 
            this.lblNodeY.AutoSize = true;
            this.lblNodeY.Location = new System.Drawing.Point(224, 22);
            this.lblNodeY.Name = "lblNodeY";
            this.lblNodeY.Size = new System.Drawing.Size(17, 13);
            this.lblNodeY.TabIndex = 4;
            this.lblNodeY.Text = "Y:";
            // 
            // btnAddLineBySelect
            // 
            this.btnAddLineBySelect.Location = new System.Drawing.Point(106, 109);
            this.btnAddLineBySelect.Name = "btnAddLineBySelect";
            this.btnAddLineBySelect.Size = new System.Drawing.Size(120, 25);
            this.btnAddLineBySelect.TabIndex = 18;
            this.btnAddLineBySelect.Text = "Add Line (select)";
            this.btnAddLineBySelect.UseVisualStyleBackColor = true;
            this.btnAddLineBySelect.Click += new System.EventHandler(this.BtnAddLineBySelect_Click);
            // 
            // txtNodeY
            // 
            this.txtNodeY.Location = new System.Drawing.Point(245, 19);
            this.txtNodeY.Name = "txtNodeY";
            this.txtNodeY.Size = new System.Drawing.Size(60, 20);
            this.txtNodeY.TabIndex = 5;
            // 
            // btnAddLine
            // 
            this.btnAddLine.Location = new System.Drawing.Point(10, 109);
            this.btnAddLine.Name = "btnAddLine";
            this.btnAddLine.Size = new System.Drawing.Size(90, 25);
            this.btnAddLine.TabIndex = 17;
            this.btnAddLine.Text = "Add Line";
            this.btnAddLine.UseVisualStyleBackColor = true;
            this.btnAddLine.Click += new System.EventHandler(this.BtnAddLine_Click);
            // 
            // btnAddNode
            // 
            this.btnAddNode.Location = new System.Drawing.Point(10, 45);
            this.btnAddNode.Name = "btnAddNode";
            this.btnAddNode.Size = new System.Drawing.Size(90, 25);
            this.btnAddNode.TabIndex = 6;
            this.btnAddNode.Text = "Add Node";
            this.btnAddNode.UseVisualStyleBackColor = true;
            this.btnAddNode.Click += new System.EventHandler(this.BtnAddNode_Click);
            // 
            // btnAddNodeOnLine
            // 
            this.btnAddNodeOnLine.Location = new System.Drawing.Point(106, 45);
            this.btnAddNodeOnLine.Name = "btnAddNodeOnLine";
            this.btnAddNodeOnLine.Size = new System.Drawing.Size(120, 25);
            this.btnAddNodeOnLine.TabIndex = 7;
            this.btnAddNodeOnLine.Text = "Add Node On Line";
            this.btnAddNodeOnLine.UseVisualStyleBackColor = true;
            this.btnAddNodeOnLine.Click += new System.EventHandler(this.BtnAddNodeOnLine_Click);
            // 
            // txtLineB
            // 
            this.txtLineB.Location = new System.Drawing.Point(192, 83);
            this.txtLineB.Name = "txtLineB";
            this.txtLineB.Size = new System.Drawing.Size(60, 20);
            this.txtLineB.TabIndex = 16;
            // 
            // lblLineB
            // 
            this.lblLineB.AutoSize = true;
            this.lblLineB.Location = new System.Drawing.Point(134, 86);
            this.lblLineB.Name = "lblLineB";
            this.lblLineB.Size = new System.Drawing.Size(52, 13);
            this.lblLineB.TabIndex = 15;
            this.lblLineB.Text = "EndNode";
            // 
            // lblLineA
            // 
            this.lblLineA.AutoSize = true;
            this.lblLineA.Location = new System.Drawing.Point(7, 86);
            this.lblLineA.Name = "lblLineA";
            this.lblLineA.Size = new System.Drawing.Size(55, 13);
            this.lblLineA.TabIndex = 13;
            this.lblLineA.Text = "StartNode";
            // 
            // txtLineA
            // 
            this.txtLineA.Location = new System.Drawing.Point(68, 83);
            this.txtLineA.Name = "txtLineA";
            this.txtLineA.Size = new System.Drawing.Size(60, 20);
            this.txtLineA.TabIndex = 14;
            // 
            // groupBox1
            // 
            this.groupBox1.Controls.Add(this.chkShowLineIds);
            this.groupBox1.Controls.Add(this.chkShowDimensions);
            this.groupBox1.Controls.Add(this.chkShowMinMax);
            this.groupBox1.Controls.Add(this.chkShowNodeIds);
            this.groupBox1.Controls.Add(this.chkShowSectionInfo);
            this.groupBox1.Controls.Add(this.chkShowBuckling);
            this.groupBox1.Controls.Add(this.chkShowUniformLoads);
            this.groupBox1.Controls.Add(this.chkShowNodalLoads);
            this.groupBox1.Controls.Add(this.chkShowDeflGroups);
            this.groupBox1.Location = new System.Drawing.Point(837, 6);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(494, 95);
            this.groupBox1.TabIndex = 41;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "View States";
            // 
            // chkShowLineIds
            // 
            this.chkShowLineIds.AutoSize = true;
            this.chkShowLineIds.Checked = true;
            this.chkShowLineIds.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkShowLineIds.Location = new System.Drawing.Point(15, 38);
            this.chkShowLineIds.Name = "chkShowLineIds";
            this.chkShowLineIds.Size = new System.Drawing.Size(99, 17);
            this.chkShowLineIds.TabIndex = 9;
            this.chkShowLineIds.Text = "Çizgi No Göster";
            this.chkShowLineIds.UseVisualStyleBackColor = true;
            this.chkShowLineIds.CheckedChanged += new System.EventHandler(this.ChkDisplayOption_CheckedChanged);
            // 
            // chkShowDimensions
            // 
            this.chkShowDimensions.AutoSize = true;
            this.chkShowDimensions.Checked = true;
            this.chkShowDimensions.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkShowDimensions.Location = new System.Drawing.Point(15, 61);
            this.chkShowDimensions.Name = "chkShowDimensions";
            this.chkShowDimensions.Size = new System.Drawing.Size(95, 17);
            this.chkShowDimensions.TabIndex = 11;
            this.chkShowDimensions.Text = "Ölçüleri Göster";
            this.chkShowDimensions.UseVisualStyleBackColor = true;
            this.chkShowDimensions.CheckedChanged += new System.EventHandler(this.ChkDisplayOption_CheckedChanged);
            // 
            // chkShowMinMax
            // 
            this.chkShowMinMax.AutoSize = true;
            this.chkShowMinMax.Checked = true;
            this.chkShowMinMax.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkShowMinMax.Location = new System.Drawing.Point(362, 36);
            this.chkShowMinMax.Name = "chkShowMinMax";
            this.chkShowMinMax.Size = new System.Drawing.Size(102, 17);
            this.chkShowMinMax.TabIndex = 10;
            this.chkShowMinMax.Text = "Min/Max Göster";
            this.chkShowMinMax.UseVisualStyleBackColor = true;
            this.chkShowMinMax.CheckedChanged += new System.EventHandler(this.ChkDisplayOption_CheckedChanged);
            // 
            // chkShowNodeIds
            // 
            this.chkShowNodeIds.AutoSize = true;
            this.chkShowNodeIds.Checked = true;
            this.chkShowNodeIds.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkShowNodeIds.Location = new System.Drawing.Point(362, 16);
            this.chkShowNodeIds.Name = "chkShowNodeIds";
            this.chkShowNodeIds.Size = new System.Drawing.Size(103, 17);
            this.chkShowNodeIds.TabIndex = 8;
            this.chkShowNodeIds.Text = "Node No Göster";
            this.chkShowNodeIds.UseVisualStyleBackColor = true;
            this.chkShowNodeIds.CheckedChanged += new System.EventHandler(this.ChkDisplayOption_CheckedChanged);
            // 
            // chkShowSectionInfo
            // 
            this.chkShowSectionInfo.AutoSize = true;
            this.chkShowSectionInfo.Checked = true;
            this.chkShowSectionInfo.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkShowSectionInfo.Location = new System.Drawing.Point(15, 18);
            this.chkShowSectionInfo.Name = "chkShowSectionInfo";
            this.chkShowSectionInfo.Size = new System.Drawing.Size(130, 17);
            this.chkShowSectionInfo.TabIndex = 12;
            this.chkShowSectionInfo.Text = "Kesit/Malzeme Göster";
            this.chkShowSectionInfo.UseVisualStyleBackColor = true;
            this.chkShowSectionInfo.CheckedChanged += new System.EventHandler(this.ChkDisplayOption_CheckedChanged);
            // 
            // chkShowBuckling
            // 
            this.chkShowBuckling.AutoSize = true;
            this.chkShowBuckling.Checked = true;
            this.chkShowBuckling.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkShowBuckling.Location = new System.Drawing.Point(251, 36);
            this.chkShowBuckling.Name = "chkShowBuckling";
            this.chkShowBuckling.Size = new System.Drawing.Size(105, 17);
            this.chkShowBuckling.TabIndex = 13;
            this.chkShowBuckling.Text = "Buckling Params";
            this.chkShowBuckling.UseVisualStyleBackColor = true;
            this.chkShowBuckling.CheckedChanged += new System.EventHandler(this.ChkDisplayOption_CheckedChanged);
            // 
            // chkShowUniformLoads
            // 
            this.chkShowUniformLoads.AutoSize = true;
            this.chkShowUniformLoads.Checked = true;
            this.chkShowUniformLoads.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkShowUniformLoads.Location = new System.Drawing.Point(151, 18);
            this.chkShowUniformLoads.Name = "chkShowUniformLoads";
            this.chkShowUniformLoads.Size = new System.Drawing.Size(94, 17);
            this.chkShowUniformLoads.TabIndex = 14;
            this.chkShowUniformLoads.Text = "Uniform Loads";
            this.chkShowUniformLoads.UseVisualStyleBackColor = true;
            this.chkShowUniformLoads.CheckedChanged += new System.EventHandler(this.ChkDisplayOption_CheckedChanged);
            // 
            // chkShowNodalLoads
            // 
            this.chkShowNodalLoads.AutoSize = true;
            this.chkShowNodalLoads.Checked = true;
            this.chkShowNodalLoads.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkShowNodalLoads.Location = new System.Drawing.Point(151, 38);
            this.chkShowNodalLoads.Name = "chkShowNodalLoads";
            this.chkShowNodalLoads.Size = new System.Drawing.Size(86, 17);
            this.chkShowNodalLoads.TabIndex = 15;
            this.chkShowNodalLoads.Text = "Nodal Loads";
            this.chkShowNodalLoads.UseVisualStyleBackColor = true;
            this.chkShowNodalLoads.CheckedChanged += new System.EventHandler(this.ChkDisplayOption_CheckedChanged);
            // 
            // chkShowDeflGroups
            // 
            this.chkShowDeflGroups.AutoSize = true;
            this.chkShowDeflGroups.Checked = true;
            this.chkShowDeflGroups.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkShowDeflGroups.Location = new System.Drawing.Point(251, 16);
            this.chkShowDeflGroups.Name = "chkShowDeflGroups";
            this.chkShowDeflGroups.Size = new System.Drawing.Size(111, 17);
            this.chkShowDeflGroups.TabIndex = 50;
            this.chkShowDeflGroups.Text = "Deflection Groups";
            this.chkShowDeflGroups.UseVisualStyleBackColor = true;
            this.chkShowDeflGroups.CheckedChanged += new System.EventHandler(this.ChkDisplayOption_CheckedChanged);
            // 
            // btnAssignMaterial
            // 
            this.btnAssignMaterial.BackColor = System.Drawing.Color.LightCyan;
            this.btnAssignMaterial.Location = new System.Drawing.Point(6, 18);
            this.btnAssignMaterial.Name = "btnAssignMaterial";
            this.btnAssignMaterial.Size = new System.Drawing.Size(110, 25);
            this.btnAssignMaterial.TabIndex = 38;
            this.btnAssignMaterial.Text = "Material";
            this.btnAssignMaterial.UseVisualStyleBackColor = false;
            this.btnAssignMaterial.Click += new System.EventHandler(this.BtnAssignMaterial_Click);
            // 
            // btnSection
            // 
            this.btnSection.BackColor = System.Drawing.Color.LightCyan;
            this.btnSection.Location = new System.Drawing.Point(6, 48);
            this.btnSection.Name = "btnSection";
            this.btnSection.Size = new System.Drawing.Size(110, 25);
            this.btnSection.TabIndex = 37;
            this.btnSection.Text = "Sections";
            this.btnSection.UseVisualStyleBackColor = false;
            this.btnSection.Click += new System.EventHandler(this.BtnSection_Click);
            // 
            // btnAddLoad
            // 
            this.btnAddLoad.Location = new System.Drawing.Point(238, 18);
            this.btnAddLoad.Name = "btnAddLoad";
            this.btnAddLoad.Size = new System.Drawing.Size(110, 25);
            this.btnAddLoad.TabIndex = 7;
            this.btnAddLoad.Text = "Add Nodal Load";
            this.btnAddLoad.UseVisualStyleBackColor = true;
            this.btnAddLoad.Click += new System.EventHandler(this.BtnAddLoad_Click);
            // 
            // btnAddLoadLine
            // 
            this.btnAddLoadLine.Location = new System.Drawing.Point(238, 49);
            this.btnAddLoadLine.Name = "btnAddLoadLine";
            this.btnAddLoadLine.Size = new System.Drawing.Size(110, 25);
            this.btnAddLoadLine.TabIndex = 19;
            this.btnAddLoadLine.Text = "Add Line Load";
            this.btnAddLoadLine.UseVisualStyleBackColor = true;
            this.btnAddLoadLine.Click += new System.EventHandler(this.BtnAddLoadLine_Click);
            // 
            // btnZoomExtent
            // 
            this.btnZoomExtent.Location = new System.Drawing.Point(627, 16);
            this.btnZoomExtent.Name = "btnZoomExtent";
            this.btnZoomExtent.Size = new System.Drawing.Size(90, 25);
            this.btnZoomExtent.TabIndex = 26;
            this.btnZoomExtent.Text = "Zoom Extent";
            this.btnZoomExtent.UseVisualStyleBackColor = true;
            this.btnZoomExtent.Click += new System.EventHandler(this.ZoomExtent_Click);
            // 
            // btnSolve
            // 
            this.btnSolve.BackColor = System.Drawing.Color.LightGreen;
            this.btnSolve.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(162)));
            this.btnSolve.Location = new System.Drawing.Point(1110, 26);
            this.btnSolve.Name = "btnSolve";
            this.btnSolve.Size = new System.Drawing.Size(128, 25);
            this.btnSolve.TabIndex = 27;
            this.btnSolve.Text = "STATIC";
            this.btnSolve.UseVisualStyleBackColor = false;
            this.btnSolve.Click += new System.EventHandler(this.BtnSolve_Click);
            // 
            // lblUnit
            // 
            this.lblUnit.AutoSize = true;
            this.lblUnit.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(162)));
            this.lblUnit.Location = new System.Drawing.Point(12, 22);
            this.lblUnit.Name = "lblUnit";
            this.lblUnit.Size = new System.Drawing.Size(30, 13);
            this.lblUnit.TabIndex = 28;
            this.lblUnit.Text = "Unit";
            // 
            // cmbUnitSystem
            // 
            this.cmbUnitSystem.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbUnitSystem.FormattingEnabled = true;
            this.cmbUnitSystem.Items.AddRange(new object[] {
            "Metric",
            "Imperial"});
            this.cmbUnitSystem.Location = new System.Drawing.Point(48, 19);
            this.cmbUnitSystem.Name = "cmbUnitSystem";
            this.cmbUnitSystem.Size = new System.Drawing.Size(80, 21);
            this.cmbUnitSystem.TabIndex = 29;
            this.cmbUnitSystem.SelectedIndexChanged += new System.EventHandler(this.CmbUnitSystem_SelectedIndexChanged);
            // 
            // btnNewModel
            // 
            this.btnNewModel.Location = new System.Drawing.Point(138, 16);
            this.btnNewModel.Name = "btnNewModel";
            this.btnNewModel.Size = new System.Drawing.Size(60, 25);
            this.btnNewModel.TabIndex = 30;
            this.btnNewModel.Text = "New";
            this.btnNewModel.UseVisualStyleBackColor = true;
            this.btnNewModel.Click += new System.EventHandler(this.BtnNewModel_Click);
            // 
            // btnLoadModel
            // 
            this.btnLoadModel.Location = new System.Drawing.Point(204, 16);
            this.btnLoadModel.Name = "btnLoadModel";
            this.btnLoadModel.Size = new System.Drawing.Size(60, 25);
            this.btnLoadModel.TabIndex = 31;
            this.btnLoadModel.Text = "Load";
            this.btnLoadModel.UseVisualStyleBackColor = true;
            this.btnLoadModel.Click += new System.EventHandler(this.BtnLoadModel_Click);
            // 
            // btnImportDxf
            // 
            this.btnImportDxf.BackColor = System.Drawing.Color.LightYellow;
            this.btnImportDxf.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(162)));
            this.btnImportDxf.Location = new System.Drawing.Point(270, 16);
            this.btnImportDxf.Name = "btnImportDxf";
            this.btnImportDxf.Size = new System.Drawing.Size(87, 25);
            this.btnImportDxf.TabIndex = 32;
            this.btnImportDxf.Text = "Import DXF";
            this.btnImportDxf.UseVisualStyleBackColor = false;
            this.btnImportDxf.Click += new System.EventHandler(this.BtnImportDxf_Click);
            // 
            // btnSaveModel
            // 
            this.btnSaveModel.Location = new System.Drawing.Point(363, 16);
            this.btnSaveModel.Name = "btnSaveModel";
            this.btnSaveModel.Size = new System.Drawing.Size(60, 25);
            this.btnSaveModel.TabIndex = 33;
            this.btnSaveModel.Text = "Save";
            this.btnSaveModel.UseVisualStyleBackColor = true;
            this.btnSaveModel.Click += new System.EventHandler(this.BtnSaveModel_Click);
            // 
            // btnSaveAsModel
            // 
            this.btnSaveAsModel.Location = new System.Drawing.Point(429, 16);
            this.btnSaveAsModel.Name = "btnSaveAsModel";
            this.btnSaveAsModel.Size = new System.Drawing.Size(60, 25);
            this.btnSaveAsModel.TabIndex = 34;
            this.btnSaveAsModel.Text = "Save As";
            this.btnSaveAsModel.UseVisualStyleBackColor = true;
            this.btnSaveAsModel.Click += new System.EventHandler(this.BtnSaveAsModel_Click);
            // 
            // btnUndo
            // 
            this.btnUndo.Enabled = false;
            this.btnUndo.Location = new System.Drawing.Point(495, 16);
            this.btnUndo.Name = "btnUndo";
            this.btnUndo.Size = new System.Drawing.Size(60, 25);
            this.btnUndo.TabIndex = 35;
            this.btnUndo.Text = "Undo";
            this.btnUndo.UseVisualStyleBackColor = true;
            this.btnUndo.Click += new System.EventHandler(this.BtnUndo_Click);
            // 
            // btnRedo
            // 
            this.btnRedo.Enabled = false;
            this.btnRedo.Location = new System.Drawing.Point(561, 16);
            this.btnRedo.Name = "btnRedo";
            this.btnRedo.Size = new System.Drawing.Size(60, 25);
            this.btnRedo.TabIndex = 36;
            this.btnRedo.Text = "Redo";
            this.btnRedo.UseVisualStyleBackColor = true;
            this.btnRedo.Click += new System.EventHandler(this.BtnRedo_Click);
            // 
            // btnModal
            // 
            this.btnModal.BackColor = System.Drawing.Color.Khaki;
            this.btnModal.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F, System.Drawing.FontStyle.Bold);
            this.btnModal.Location = new System.Drawing.Point(1110, 86);
            this.btnModal.Name = "btnModal";
            this.btnModal.Size = new System.Drawing.Size(128, 25);
            this.btnModal.TabIndex = 54;
            this.btnModal.Text = "MODAL";
            this.btnModal.UseVisualStyleBackColor = false;
            this.btnModal.Click += new System.EventHandler(this.BtnModal_Click);
            // 
            // btnConnections
            // 
            this.btnConnections.BackColor = System.Drawing.Color.Gray;
            this.btnConnections.Enabled = false;
            this.btnConnections.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F, System.Drawing.FontStyle.Bold);
            this.btnConnections.Location = new System.Drawing.Point(1110, 116);
            this.btnConnections.Name = "btnConnections";
            this.btnConnections.Size = new System.Drawing.Size(128, 25);
            this.btnConnections.TabIndex = 55;
            this.btnConnections.Text = "CONNECTIONS";
            this.btnConnections.UseVisualStyleBackColor = false;
            this.btnConnections.Click += new System.EventHandler(this.BtnConnections_Click);
            // 
            // btnDesignCheck
            // 
            this.btnDesignCheck.BackColor = System.Drawing.Color.Gray;
            this.btnDesignCheck.Enabled = false;
            this.btnDesignCheck.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(162)));
            this.btnDesignCheck.ForeColor = System.Drawing.Color.White;
            this.btnDesignCheck.Location = new System.Drawing.Point(1110, 56);
            this.btnDesignCheck.Name = "btnDesignCheck";
            this.btnDesignCheck.Size = new System.Drawing.Size(128, 25);
            this.btnDesignCheck.TabIndex = 39;
            this.btnDesignCheck.Text = "AISI Checks";
            this.btnDesignCheck.UseVisualStyleBackColor = false;
            this.btnDesignCheck.Click += new System.EventHandler(this.BtnDesignCheck_Click);
            // 
            // canvas
            // 
            this.canvas.BackColor = System.Drawing.Color.White;
            this.canvas.Dock = System.Windows.Forms.DockStyle.Fill;
            this.canvas.Location = new System.Drawing.Point(0, 134);
            this.canvas.Name = "canvas";
            this.canvas.Size = new System.Drawing.Size(1015, 623);
            this.canvas.TabIndex = 1;
            this.canvas.TabStop = false;
            this.canvas.Paint += new System.Windows.Forms.PaintEventHandler(this.Canvas_Paint);
            this.canvas.MouseDown += new System.Windows.Forms.MouseEventHandler(this.Canvas_MouseDown);
            this.canvas.MouseEnter += new System.EventHandler(this.Canvas_MouseEnter);
            this.canvas.MouseMove += new System.Windows.Forms.MouseEventHandler(this.Canvas_MouseMove);
            this.canvas.MouseUp += new System.Windows.Forms.MouseEventHandler(this.Canvas_MouseUp);
            this.canvas.MouseWheel += new System.Windows.Forms.MouseEventHandler(this.Canvas_MouseWheel);
            // 
            // statusLabel
            // 
            this.statusLabel.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.statusLabel.Location = new System.Drawing.Point(0, 735);
            this.statusLabel.Name = "statusLabel";
            this.statusLabel.Size = new System.Drawing.Size(1015, 22);
            this.statusLabel.TabIndex = 0;
            this.statusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // lstNodes
            // 
            this.lstNodes.Dock = System.Windows.Forms.DockStyle.Right;
            this.lstNodes.FormattingEnabled = true;
            this.lstNodes.Location = new System.Drawing.Point(1195, 134);
            this.lstNodes.Name = "lstNodes";
            this.lstNodes.SelectionMode = System.Windows.Forms.SelectionMode.MultiExtended;
            this.lstNodes.Size = new System.Drawing.Size(180, 623);
            this.lstNodes.TabIndex = 3;
            this.lstNodes.SelectedIndexChanged += new System.EventHandler(this.LstNodes_SelectedIndexChanged);
            // 
            // lstLines
            // 
            this.lstLines.Dock = System.Windows.Forms.DockStyle.Right;
            this.lstLines.FormattingEnabled = true;
            this.lstLines.Location = new System.Drawing.Point(1015, 134);
            this.lstLines.Name = "lstLines";
            this.lstLines.SelectionMode = System.Windows.Forms.SelectionMode.MultiExtended;
            this.lstLines.Size = new System.Drawing.Size(180, 623);
            this.lstLines.TabIndex = 2;
            this.lstLines.SelectedIndexChanged += new System.EventHandler(this.LstLines_SelectedIndexChanged);
            // 
            // mainMenu
            // 
            this.mainMenu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miFile,
            this.miEdit,
            this.miGeometry,
            this.miView,
            this.miSettings,
            this.miLoads,
            this.miAnalysis,
            this.miDesign,
            this.miExport});
            this.mainMenu.Location = new System.Drawing.Point(0, 0);
            this.mainMenu.Name = "mainMenu";
            this.mainMenu.Size = new System.Drawing.Size(1375, 24);
            this.mainMenu.TabIndex = 5;
            // 
            // miFile
            // 
            this.miFile.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miNew,
            this.miOpen,
            this.sep1,
            this.miSave,
            this.miSaveAs,
            this.sep2,
            this.miImportDxf,
            this.sep3,
            this.miExit});
            this.miFile.Name = "miFile";
            this.miFile.Size = new System.Drawing.Size(37, 20);
            this.miFile.Text = "&File";
            // 
            // miNew
            // 
            this.miNew.Name = "miNew";
            this.miNew.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.N)));
            this.miNew.Size = new System.Drawing.Size(195, 22);
            this.miNew.Text = "&New Model";
            this.miNew.Click += new System.EventHandler(this.BtnNewModel_Click);
            // 
            // miOpen
            // 
            this.miOpen.Name = "miOpen";
            this.miOpen.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.O)));
            this.miOpen.Size = new System.Drawing.Size(195, 22);
            this.miOpen.Text = "&Open...";
            this.miOpen.Click += new System.EventHandler(this.BtnLoadModel_Click);
            // 
            // sep1
            // 
            this.sep1.Name = "sep1";
            this.sep1.Size = new System.Drawing.Size(192, 6);
            // 
            // miSave
            // 
            this.miSave.Name = "miSave";
            this.miSave.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.S)));
            this.miSave.Size = new System.Drawing.Size(195, 22);
            this.miSave.Text = "&Save";
            this.miSave.Click += new System.EventHandler(this.BtnSaveModel_Click);
            // 
            // miSaveAs
            // 
            this.miSaveAs.Name = "miSaveAs";
            this.miSaveAs.ShortcutKeys = ((System.Windows.Forms.Keys)(((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Shift) 
            | System.Windows.Forms.Keys.S)));
            this.miSaveAs.Size = new System.Drawing.Size(195, 22);
            this.miSaveAs.Text = "Save &As...";
            this.miSaveAs.Click += new System.EventHandler(this.BtnSaveAsModel_Click);
            // 
            // sep2
            // 
            this.sep2.Name = "sep2";
            this.sep2.Size = new System.Drawing.Size(192, 6);
            // 
            // miImportDxf
            // 
            this.miImportDxf.Name = "miImportDxf";
            this.miImportDxf.Size = new System.Drawing.Size(195, 22);
            this.miImportDxf.Text = "Import &DXF...";
            this.miImportDxf.Click += new System.EventHandler(this.BtnImportDxf_Click);
            // 
            // sep3
            // 
            this.sep3.Name = "sep3";
            this.sep3.Size = new System.Drawing.Size(192, 6);
            // 
            // miExit
            // 
            this.miExit.Name = "miExit";
            this.miExit.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.F4)));
            this.miExit.Size = new System.Drawing.Size(195, 22);
            this.miExit.Text = "E&xit";
            this.miExit.Click += new System.EventHandler(this.MiExit_Click);
            // 
            // miEdit
            // 
            this.miEdit.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miUndo,
            this.miRedo,
            this.sep4,
            this.miClearSelection});
            this.miEdit.Name = "miEdit";
            this.miEdit.Size = new System.Drawing.Size(39, 20);
            this.miEdit.Text = "&Edit";
            // 
            // miUndo
            // 
            this.miUndo.Name = "miUndo";
            this.miUndo.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Z)));
            this.miUndo.Size = new System.Drawing.Size(152, 22);
            this.miUndo.Text = "&Undo";
            this.miUndo.Click += new System.EventHandler(this.BtnUndo_Click);
            // 
            // miRedo
            // 
            this.miRedo.Name = "miRedo";
            this.miRedo.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Y)));
            this.miRedo.Size = new System.Drawing.Size(152, 22);
            this.miRedo.Text = "&Redo";
            this.miRedo.Click += new System.EventHandler(this.BtnRedo_Click);
            // 
            // sep4
            // 
            this.sep4.Name = "sep4";
            this.sep4.Size = new System.Drawing.Size(149, 6);
            // 
            // miClearSelection
            // 
            this.miClearSelection.Name = "miClearSelection";
            this.miClearSelection.Size = new System.Drawing.Size(152, 22);
            this.miClearSelection.Text = "&Clear Selection";
            this.miClearSelection.Click += new System.EventHandler(this.BtnClear_Click);
            // 
            // miGeometry
            // 
            this.miGeometry.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miGeoNode,
            this.miGeoLine,
            this.miGeoSupport});
            this.miGeometry.Name = "miGeometry";
            this.miGeometry.Size = new System.Drawing.Size(71, 20);
            this.miGeometry.Text = "&Geometry";
            // 
            // miGeoNode
            // 
            this.miGeoNode.Name = "miGeoNode";
            this.miGeoNode.Size = new System.Drawing.Size(125, 22);
            this.miGeoNode.Text = "&Node...";
            this.miGeoNode.Click += new System.EventHandler(this.MiGeoNode_Click);
            // 
            // miGeoLine
            // 
            this.miGeoLine.Name = "miGeoLine";
            this.miGeoLine.Size = new System.Drawing.Size(125, 22);
            this.miGeoLine.Text = "&Line...";
            this.miGeoLine.Click += new System.EventHandler(this.MiGeoLine_Click);
            // 
            // miGeoSupport
            // 
            this.miGeoSupport.Name = "miGeoSupport";
            this.miGeoSupport.Size = new System.Drawing.Size(125, 22);
            this.miGeoSupport.Text = "&Support...";
            this.miGeoSupport.Click += new System.EventHandler(this.MiGeoSupport_Click);
            // 
            // miView
            // 
            this.miView.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miZoomExtent,
            this.sep5,
            this.miShowSectionInfo,
            this.miShowLineIds,
            this.miShowNodeIds,
            this.miShowMinMax,
            this.miShowDimensions,
            this.sep6,
            this.miShowUniformLoads,
            this.miShowNodalLoads,
            this.miShowDeflGroups,
            this.miShowBuckling});
            this.miView.Name = "miView";
            this.miView.Size = new System.Drawing.Size(44, 20);
            this.miView.Text = "&View";
            // 
            // miZoomExtent
            // 
            this.miZoomExtent.Name = "miZoomExtent";
            this.miZoomExtent.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.E)));
            this.miZoomExtent.Size = new System.Drawing.Size(191, 22);
            this.miZoomExtent.Text = "Zoom &Extent";
            this.miZoomExtent.Click += new System.EventHandler(this.ZoomExtent_Click);
            // 
            // sep5
            // 
            this.sep5.Name = "sep5";
            this.sep5.Size = new System.Drawing.Size(188, 6);
            // 
            // miShowSectionInfo
            // 
            this.miShowSectionInfo.Name = "miShowSectionInfo";
            this.miShowSectionInfo.Size = new System.Drawing.Size(191, 22);
            this.miShowSectionInfo.Text = "Section / Material Info";
            // 
            // miShowLineIds
            // 
            this.miShowLineIds.Name = "miShowLineIds";
            this.miShowLineIds.Size = new System.Drawing.Size(191, 22);
            this.miShowLineIds.Text = "Line Numbers";
            // 
            // miShowNodeIds
            // 
            this.miShowNodeIds.Name = "miShowNodeIds";
            this.miShowNodeIds.Size = new System.Drawing.Size(191, 22);
            this.miShowNodeIds.Text = "Node Numbers";
            // 
            // miShowMinMax
            // 
            this.miShowMinMax.Name = "miShowMinMax";
            this.miShowMinMax.Size = new System.Drawing.Size(191, 22);
            this.miShowMinMax.Text = "Min / Max";
            // 
            // miShowDimensions
            // 
            this.miShowDimensions.Name = "miShowDimensions";
            this.miShowDimensions.Size = new System.Drawing.Size(191, 22);
            this.miShowDimensions.Text = "Dimensions";
            // 
            // sep6
            // 
            this.sep6.Name = "sep6";
            this.sep6.Size = new System.Drawing.Size(188, 6);
            // 
            // miShowUniformLoads
            // 
            this.miShowUniformLoads.Name = "miShowUniformLoads";
            this.miShowUniformLoads.Size = new System.Drawing.Size(191, 22);
            this.miShowUniformLoads.Text = "Uniform Loads";
            // 
            // miShowNodalLoads
            // 
            this.miShowNodalLoads.Name = "miShowNodalLoads";
            this.miShowNodalLoads.Size = new System.Drawing.Size(191, 22);
            this.miShowNodalLoads.Text = "Nodal Loads";
            // 
            // miShowDeflGroups
            // 
            this.miShowDeflGroups.Name = "miShowDeflGroups";
            this.miShowDeflGroups.Size = new System.Drawing.Size(191, 22);
            this.miShowDeflGroups.Text = "Deflection Groups";
            // 
            // miShowBuckling
            // 
            this.miShowBuckling.Name = "miShowBuckling";
            this.miShowBuckling.Size = new System.Drawing.Size(191, 22);
            this.miShowBuckling.Text = "Buckling Parameters";
            // 
            // miSettings
            // 
            this.miSettings.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miUnits,
            this.sep7,
            this.miCode,
            this.miSections,
            this.miMaterials});
            this.miSettings.Name = "miSettings";
            this.miSettings.Size = new System.Drawing.Size(61, 20);
            this.miSettings.Text = "&Settings";
            // 
            // miUnits
            // 
            this.miUnits.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miMetric,
            this.miImperial});
            this.miUnits.Name = "miUnits";
            this.miUnits.Size = new System.Drawing.Size(137, 22);
            this.miUnits.Text = "&Unit System";
            // 
            // miMetric
            // 
            this.miMetric.Name = "miMetric";
            this.miMetric.Size = new System.Drawing.Size(158, 22);
            this.miMetric.Text = "&Metric (kN, m)";
            this.miMetric.Click += new System.EventHandler(this.MiMetric_Click);
            // 
            // miImperial
            // 
            this.miImperial.Name = "miImperial";
            this.miImperial.Size = new System.Drawing.Size(158, 22);
            this.miImperial.Text = "&Imperial (kip, ft)";
            this.miImperial.Click += new System.EventHandler(this.MiImperial_Click);
            // 
            // sep7
            // 
            this.sep7.Name = "sep7";
            this.sep7.Size = new System.Drawing.Size(134, 6);
            // 
            // miCode
            // 
            this.miCode.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miLoadCode,
            this.miDesignCode});
            this.miCode.Name = "miCode";
            this.miCode.Size = new System.Drawing.Size(137, 22);
            this.miCode.Text = "&Code";
            // 
            // miLoadCode
            // 
            this.miLoadCode.Enabled = false;
            this.miLoadCode.Name = "miLoadCode";
            this.miLoadCode.Size = new System.Drawing.Size(134, 22);
            this.miLoadCode.Text = "&Load (later)";
            // 
            // miDesignCode
            // 
            this.miDesignCode.Name = "miDesignCode";
            this.miDesignCode.Size = new System.Drawing.Size(134, 22);
            this.miDesignCode.Text = "&Design...";
            this.miDesignCode.Click += new System.EventHandler(this.MiDesignCode_Click);
            // 
            // miSections
            // 
            this.miSections.Name = "miSections";
            this.miSections.Size = new System.Drawing.Size(137, 22);
            this.miSections.Text = "&Sections...";
            this.miSections.Click += new System.EventHandler(this.BtnSection_Click);
            // 
            // miMaterials
            // 
            this.miMaterials.Name = "miMaterials";
            this.miMaterials.Size = new System.Drawing.Size(137, 22);
            this.miMaterials.Text = "&Materials...";
            this.miMaterials.Click += new System.EventHandler(this.BtnAssignMaterial_Click);
            // 
            // miLoads
            // 
            this.miLoads.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miNodeLoad,
            this.miLineLoad});
            this.miLoads.Name = "miLoads";
            this.miLoads.Size = new System.Drawing.Size(50, 20);
            this.miLoads.Text = "&Loads";
            // 
            // miNodeLoad
            // 
            this.miNodeLoad.Name = "miNodeLoad";
            this.miNodeLoad.Size = new System.Drawing.Size(141, 22);
            this.miNodeLoad.Text = "&Node Load...";
            this.miNodeLoad.Click += new System.EventHandler(this.BtnAddLoad_Click);
            // 
            // miLineLoad
            // 
            this.miLineLoad.Name = "miLineLoad";
            this.miLineLoad.Size = new System.Drawing.Size(141, 22);
            this.miLineLoad.Text = "&Line Load...";
            this.miLineLoad.Click += new System.EventHandler(this.BtnAddLoadLine_Click);
            // 
            // miAnalysis
            // 
            this.miAnalysis.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miStatic,
            this.miModal});
            this.miAnalysis.Name = "miAnalysis";
            this.miAnalysis.Size = new System.Drawing.Size(62, 20);
            this.miAnalysis.Text = "&Analysis";
            // 
            // miStatic
            // 
            this.miStatic.Name = "miStatic";
            this.miStatic.ShortcutKeys = System.Windows.Forms.Keys.F5;
            this.miStatic.Size = new System.Drawing.Size(154, 22);
            this.miStatic.Text = "&Static";
            this.miStatic.Click += new System.EventHandler(this.BtnSolve_Click);
            // 
            // miModal
            // 
            this.miModal.Name = "miModal";
            this.miModal.Size = new System.Drawing.Size(154, 22);
            this.miModal.Text = "&Modal Analysis";
            this.miModal.Click += new System.EventHandler(this.BtnModal_Click);
            // 
            // miDesign
            // 
            this.miDesign.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miDesignCheck,
            this.miConnections});
            this.miDesign.Name = "miDesign";
            this.miDesign.Size = new System.Drawing.Size(55, 20);
            this.miDesign.Text = "&Design";
            // 
            // miDesignCheck
            // 
            this.miDesignCheck.Name = "miDesignCheck";
            this.miDesignCheck.Size = new System.Drawing.Size(146, 22);
            this.miDesignCheck.Text = "Design &Check";
            this.miDesignCheck.Click += new System.EventHandler(this.MiDesignCheck_Click);
            // 
            // miConnections
            // 
            this.miConnections.Name = "miConnections";
            this.miConnections.Size = new System.Drawing.Size(146, 22);
            this.miConnections.Text = "C&onnections";
            this.miConnections.Click += new System.EventHandler(this.MiConnections_Click);
            // 
            // miExport
            // 
            this.miExport.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.miExportImage,
            this.miExportReport});
            this.miExport.Name = "miExport";
            this.miExport.Size = new System.Drawing.Size(52, 20);
            this.miExport.Text = "E&xport";
            // 
            // miExportImage
            // 
            this.miExportImage.Name = "miExportImage";
            this.miExportImage.Size = new System.Drawing.Size(189, 22);
            this.miExportImage.Text = "Model &Image (PNG)...";
            this.miExportImage.Click += new System.EventHandler(this.MiExportImage_Click);
            // 
            // miExportReport
            // 
            this.miExportReport.Name = "miExportReport";
            this.miExportReport.Size = new System.Drawing.Size(189, 22);
            this.miExportReport.Text = "Design &Report (PDF)...";
            this.miExportReport.Click += new System.EventHandler(this.MiExportReport_Click);
            // 
            // NodeLineForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1375, 757);
            this.Controls.Add(this.statusLabel);
            this.Controls.Add(this.canvas);
            this.Controls.Add(this.lstLines);
            this.Controls.Add(this.lstNodes);
            this.Controls.Add(this.topPanel);
            this.Controls.Add(this.mainMenu);
            this.MainMenuStrip = this.mainMenu;
            this.Name = "NodeLineForm";
            this.Text = "Arkitech Beam Analyzer";
            this.Resize += new System.EventHandler(this.NodeLineForm_Resize);
            this.topPanel.ResumeLayout(false);
            this.definitions.ResumeLayout(false);
            this.definitions.PerformLayout();
            this.groupBox2.ResumeLayout(false);
            this.groupBox2.PerformLayout();
            this.groupBox1.ResumeLayout(false);
            this.groupBox1.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.canvas)).EndInit();
            this.mainMenu.ResumeLayout(false);
            this.mainMenu.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

		}

		#endregion

		private System.Windows.Forms.MenuStrip mainMenu;
		private System.Windows.Forms.ToolStripMenuItem miFile, miNew, miOpen, miSave, miSaveAs, miImportDxf, miExit;
		private System.Windows.Forms.ToolStripMenuItem miEdit, miUndo, miRedo, miClearSelection;
		private System.Windows.Forms.ToolStripMenuItem miGeometry, miGeoNode, miGeoLine, miGeoSupport;
		private System.Windows.Forms.ToolStripMenuItem miView, miZoomExtent, miShowSectionInfo, miShowLineIds, miShowNodeIds, miShowMinMax, miShowDimensions, miShowUniformLoads, miShowNodalLoads, miShowDeflGroups, miShowBuckling;
		private System.Windows.Forms.ToolStripMenuItem miSettings, miUnits, miMetric, miImperial, miCode, miLoadCode, miDesignCode, miSections, miMaterials;
		private System.Windows.Forms.ToolStripMenuItem miLoads, miNodeLoad, miLineLoad, miAnalysis, miStatic, miModal;
		private System.Windows.Forms.ToolStripMenuItem miDesign, miDesignCheck, miConnections, miExport, miExportImage, miExportReport;
		private System.Windows.Forms.ToolStripSeparator sep1, sep2, sep3, sep4, sep5, sep6, sep7;
		private System.Windows.Forms.Panel topPanel;
		private System.Windows.Forms.PictureBox canvas;
		private System.Windows.Forms.Label lblNodeId;
		private System.Windows.Forms.Label lblNodeX;
		private System.Windows.Forms.Label lblNodeY;
		private System.Windows.Forms.Label lblLineA;
		private System.Windows.Forms.Label lblLineB;
		private System.Windows.Forms.Label lblUnit;
		private System.Windows.Forms.Label statusLabel;
		private System.Windows.Forms.TextBox txtNodeId;
		private System.Windows.Forms.TextBox txtNodeX;
		private System.Windows.Forms.TextBox txtNodeY;
		private System.Windows.Forms.TextBox txtLineA;
		private System.Windows.Forms.TextBox txtLineB;
		private System.Windows.Forms.Button btnAddNode;
		private System.Windows.Forms.Button btnAddNodeOnLine;
		private System.Windows.Forms.Button btnAddLine;
		private System.Windows.Forms.Button btnDeleteNode;
		private System.Windows.Forms.Button btnDeleteLine;
		private System.Windows.Forms.Button btnClear;
		private System.Windows.Forms.Button btnZoomExtent;
		private System.Windows.Forms.Button btnAddLoad;
		private System.Windows.Forms.Button btnSolve;
		private System.Windows.Forms.Button btnNewModel;
		private System.Windows.Forms.Button btnSaveModel;
		private System.Windows.Forms.Button btnSaveAsModel;
		private System.Windows.Forms.Button btnLoadModel;
		private System.Windows.Forms.Button btnImportDxf;
		private System.Windows.Forms.Button btnUndo;
		private System.Windows.Forms.Button btnRedo;
		private System.Windows.Forms.Button btnSection;
		private System.Windows.Forms.Button btnAssignMaterial;
		private System.Windows.Forms.Button btnDesignCheck;
		private System.Windows.Forms.Button btnAddLoadLine;
		private System.Windows.Forms.Button btnAddLineBySelect;
		private System.Windows.Forms.Button btnAddSupport;
		private System.Windows.Forms.Button btnDeleteSupport;
		private System.Windows.Forms.ComboBox cmbSectionDb;
		private System.Windows.Forms.ComboBox cmbUnitSystem;
		private System.Windows.Forms.ListBox lstNodes;
		private System.Windows.Forms.ListBox lstLines;
		private System.Windows.Forms.CheckBox chkShowNodeIds;
		private System.Windows.Forms.CheckBox chkShowLineIds;
		private System.Windows.Forms.CheckBox chkShowMinMax;
		private System.Windows.Forms.CheckBox chkShowDimensions;
		private System.Windows.Forms.CheckBox chkShowBuckling;
        private System.Windows.Forms.CheckBox chkShowUniformLoads;
        private System.Windows.Forms.CheckBox chkShowNodalLoads;
		private System.Windows.Forms.CheckBox chkShowSectionInfo;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.GroupBox groupBox1;
        private System.Windows.Forms.GroupBox groupBox2;
        private System.Windows.Forms.GroupBox definitions;
        private System.Windows.Forms.CheckBox chkShowDeflGroups;
        private System.Windows.Forms.Button btnDimH;
        private System.Windows.Forms.Button btnDimV;
        private System.Windows.Forms.Button btnDimA;
        private System.Windows.Forms.Button btnModal;
        private System.Windows.Forms.Button btnConnections;
        private System.Windows.Forms.Button btnDeflAdd;
    }
}
