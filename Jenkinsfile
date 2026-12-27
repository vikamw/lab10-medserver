pipeline {
    agent any

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Restore') {
            steps {
                sh 'dotnet restore Server/Server.csproj'
                sh 'dotnet restore Tests/Tests.csproj'
            }
        }

        stage('Build') {
            steps {
                sh 'dotnet build Server/Server.csproj --configuration Release --no-restore'
                sh 'dotnet build Tests/Tests.csproj --configuration Release --no-restore'
            }
        }

        stage('Start Server') {
            steps {
                sh 'nohup dotnet run --project Server/Server.csproj --configuration Release --no-build > server.log 2>&1 &'
                sh 'for i in $(seq 1 15); do if lsof -i :8888 > /dev/null 2>&1; then echo "Server is up"; break; fi; sleep 1; done'
                sh 'cat server.log || true'
                sh 'lsof -i :8888 || true'
            }
        }

        stage('Test') {
            steps {
                sh 'dotnet test Tests/Tests.csproj --configuration Release --no-build'
            }
        }

        stage('Stop Server') {
            steps {
                sh 'pkill -f "Server.dll" || true'
                sh 'pkill -f "dotnet run --project Server" || true'
            }
        }

        stage('Package') {
            steps {
                sh 'docker build -t lab8-medserver:${BUILD_NUMBER} -f Server/Dockerfile .'
                sh 'docker images lab8-medserver'
            }
        }

        stage('Deploy') {
            steps {
                sh 'kubectl config use-context docker-desktop'
                sh 'kubectl set image deployment/medserver server=lab8-medserver:${BUILD_NUMBER} -n default'
                sh 'kubectl rollout status deployment/medserver -n default --timeout=120s'
                sh 'kubectl get deployments -n default'
                sh 'kubectl get pods -n default'
                sh 'kubectl describe deployment medserver -n default | grep -A2 Image'
            }
        }
    }

    post {
        always {
            sh 'pkill -f "Server.dll" || true'
            sh 'pkill -f "dotnet run --project Server" || true'
        }
    }
}
