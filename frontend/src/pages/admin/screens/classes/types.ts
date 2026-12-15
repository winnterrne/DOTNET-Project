export type BranchOption = {
  id: string;
  name: string;
  rooms: string[];
};

export type TrainerOption = {
  id: string;
  fullName: string;
  branchId: string;
  branchName: string;
};
